using LangLab.Content.Application.Taxonomy;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Taxonomy;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Languages;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Taxonomy;

public sealed class EfTaxonomyRepository(ContentDbContext dbContext, HybridCache cache) : ITaxonomyRepository
{
    public async Task<IReadOnlyList<ContentCategoryDto>> ListCategoriesAsync(CancellationToken ct = default)
    {
        var cats = await dbContext.ContentCategories.AsNoTracking().OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToListAsync(ct);
        var counts = await dbContext.ContentCategoryLinks.AsNoTracking()
            .GroupBy(l => l.CategoryId)
            .Select(g => new { CategoryId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Count, ct);

        return cats.Select(c => new ContentCategoryDto(c.Id, c.Slug, c.Name, c.Description, c.DisplayOrder, counts.GetValueOrDefault(c.Id, 0))).ToArray();
    }

    public Task<ContentCategory?> FindCategoryByIdAsync(Guid id, CancellationToken ct = default) =>
        dbContext.ContentCategories.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<ContentCategory?> FindCategoryBySlugAsync(string slug, CancellationToken ct = default) =>
        dbContext.ContentCategories.FirstOrDefaultAsync(c => c.Slug == slug, ct);

    public Task AddCategoryAsync(ContentCategory category, CancellationToken ct = default)
    {
        dbContext.ContentCategories.Add(category);
        return Task.CompletedTask;
    }

    public async Task RemoveCategoryAsync(ContentCategory category, CancellationToken ct = default)
    {
        var links = await dbContext.ContentCategoryLinks.Where(l => l.CategoryId == category.Id).ToListAsync(ct);
        dbContext.ContentCategoryLinks.RemoveRange(links);
        dbContext.ContentCategories.Remove(category);
    }

    public async Task<IReadOnlyList<ContentTagDto>> ListTagsAsync(CancellationToken ct = default)
    {
        var tags = await dbContext.ContentTags.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);
        var counts = await dbContext.ContentTagLinks.AsNoTracking()
            .GroupBy(l => l.TagId)
            .Select(g => new { TagId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TagId, x => x.Count, ct);

        return tags.Select(t => new ContentTagDto(t.Id, t.Slug, t.Name, counts.GetValueOrDefault(t.Id, 0))).ToArray();
    }

    public Task<ContentTag?> FindTagByIdAsync(Guid id, CancellationToken ct = default) =>
        dbContext.ContentTags.FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<ContentTag?> FindTagBySlugAsync(string slug, CancellationToken ct = default) =>
        dbContext.ContentTags.FirstOrDefaultAsync(t => t.Slug == slug, ct);

    public Task AddTagAsync(ContentTag tag, CancellationToken ct = default)
    {
        dbContext.ContentTags.Add(tag);
        return Task.CompletedTask;
    }

    public async Task RemoveTagAsync(ContentTag tag, CancellationToken ct = default)
    {
        var links = await dbContext.ContentTagLinks.Where(l => l.TagId == tag.Id).ToListAsync(ct);
        dbContext.ContentTagLinks.RemoveRange(links);
        dbContext.ContentTags.Remove(tag);
    }

    public Task<bool> HasTagLinkAsync(string entityType, Guid entityId, Guid tagId, CancellationToken ct = default) =>
        dbContext.ContentTagLinks.AnyAsync(l => l.EntityType == entityType && l.EntityId == entityId && l.TagId == tagId, ct);

    public Task AddTagLinkAsync(ContentTagLink link, CancellationToken ct = default)
    {
        dbContext.ContentTagLinks.Add(link);
        return Task.CompletedTask;
    }

    public async Task RemoveTagLinkAsync(string entityType, Guid entityId, Guid tagId, CancellationToken ct = default)
    {
        var existing = await dbContext.ContentTagLinks
            .FirstOrDefaultAsync(l => l.EntityType == entityType && l.EntityId == entityId && l.TagId == tagId, ct);
        if (existing is not null)
        {
            dbContext.ContentTagLinks.Remove(existing);
        }
    }

    public async Task<IReadOnlyList<ContentTagDto>> GetEntityTagsAsync(string entityType, Guid entityId, CancellationToken ct = default)
    {
        return await (
            from link in dbContext.ContentTagLinks.AsNoTracking()
            join tag in dbContext.ContentTags.AsNoTracking() on link.TagId equals tag.Id
            where link.EntityType == entityType && link.EntityId == entityId
            orderby tag.Name
            select new ContentTagDto(tag.Id, tag.Slug, tag.Name, 1)
        ).ToListAsync(ct);
    }

    public async Task SetCourseCategoryAsync(Guid courseId, Guid? categoryId, DateTimeOffset nowUtc, CancellationToken ct = default)
    {
        var existing = await dbContext.ContentCategoryLinks.Where(l => l.CourseId == courseId).ToListAsync(ct);
        dbContext.ContentCategoryLinks.RemoveRange(existing);
        if (categoryId.HasValue)
        {
            dbContext.ContentCategoryLinks.Add(ContentCategoryLink.Create(courseId, categoryId.Value, nowUtc));
        }
    }

    public async Task<IReadOnlyList<CourseTaxonomySummaryDto>> SearchCoursesByTaxonomyAsync(
        string? categorySlug,
        string? tagSlug,
        string? locale,
        bool publishedOnly,
        CancellationToken ct = default)
    {
        var coursesQuery = dbContext.Courses.AsNoTracking().AsQueryable();
        if (publishedOnly)
        {
            coursesQuery = coursesQuery.Where(c => c.Status == PublicationStatus.Published);
        }

        var courses = await coursesQuery.OrderBy(c => c.Title).ToListAsync(ct);
        var categories = await dbContext.ContentCategories.AsNoTracking().ToDictionaryAsync(c => c.Id, ct);
        var catLinks = await dbContext.ContentCategoryLinks.AsNoTracking().ToDictionaryAsync(l => l.CourseId, l => l.CategoryId, ct);
        var tagsById = await dbContext.ContentTags.AsNoTracking().ToDictionaryAsync(t => t.Id, ct);
        var tagLinks = await dbContext.ContentTagLinks.AsNoTracking()
            .Where(l => l.EntityType == "Course")
            .ToListAsync(ct);

        var targetLocale = string.IsNullOrWhiteSpace(locale) ? null : LocalizedText.NormalizeLocale(locale);
        var localized = targetLocale is not null
            ? await dbContext.LocalizedTexts.AsNoTracking()
                .Where(t => t.EntityType == "Course" && t.Locale == targetLocale)
                .ToListAsync(ct)
            : [];

        var results = new List<CourseTaxonomySummaryDto>();
        foreach (var c in courses)
        {
            var catId = catLinks.TryGetValue(c.Id, out var cid) ? (Guid?)cid : null;
            var cat = catId.HasValue ? categories.GetValueOrDefault(catId.Value) : null;

            if (!string.IsNullOrWhiteSpace(categorySlug) && !string.Equals(cat?.Slug, categorySlug.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var courseTags = tagLinks
                .Where(l => l.EntityId == c.Id && tagsById.ContainsKey(l.TagId))
                .Select(l => tagsById[l.TagId])
                .Select(t => new ContentTagDto(t.Id, t.Slug, t.Name, 1))
                .ToArray();

            if (!string.IsNullOrWhiteSpace(tagSlug) && !courseTags.Any(t => string.Equals(t.Slug, tagSlug.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var titleOverride = localized.FirstOrDefault(x => x.EntityId == c.Id && x.Field == "title")?.Value;
            var summaryOverride = localized.FirstOrDefault(x => x.EntityId == c.Id && x.Field == "summary")?.Value;

            results.Add(new CourseTaxonomySummaryDto(
                c.Id,
                string.IsNullOrWhiteSpace(titleOverride) ? c.Title : titleOverride,
                string.IsNullOrWhiteSpace(summaryOverride) ? c.Summary : summaryOverride,
                c.TargetLanguage.Value,
                c.Status.ToString(),
                cat?.Id,
                cat?.Slug,
                cat?.Name,
                courseTags));
        }

        return results;
    }

    public async Task<IReadOnlyList<TranslationFieldPairDto>> GetCourseTranslationsAsync(
        Guid? courseId,
        string targetLocale,
        CancellationToken ct = default)
    {
        var q = dbContext.Courses.AsNoTracking().Include(c => c.Modules).ThenInclude(m => m.Lessons).AsQueryable();
        if (courseId.HasValue)
        {
            q = q.Where(c => c.Id == courseId.Value);
        }

        var courses = await q.OrderBy(c => c.Title).Take(20).ToListAsync(ct);
        var localized = await dbContext.LocalizedTexts.AsNoTracking()
            .Where(t => t.Locale == targetLocale)
            .ToListAsync(ct);
        var locMap = localized.ToDictionary(t => (t.EntityType, t.EntityId, t.Field), t => t.Value);

        var rows = new List<TranslationFieldPairDto>();
        foreach (var c in courses)
        {
            AddPair(rows, "Course", c.Id, "title", c.InstructionLocale, c.Title, targetLocale, locMap);
            AddPair(rows, "Course", c.Id, "summary", c.InstructionLocale, c.Summary, targetLocale, locMap);
            foreach (var l in c.Modules.OrderBy(m => m.Position).SelectMany(m => m.Lessons.OrderBy(x => x.Position)).Take(12))
            {
                AddPair(rows, "Lesson", l.Id, "title", c.InstructionLocale, l.Title, targetLocale, locMap);
                AddPair(rows, "Lesson", l.Id, "summary", c.InstructionLocale, l.Summary, targetLocale, locMap);
            }
        }

        return rows;
    }

    private static void AddPair(
        List<TranslationFieldPairDto> rows,
        string entityType,
        Guid entityId,
        string field,
        string baseLocale,
        string baseValue,
        string targetLocale,
        Dictionary<(string, Guid, string), string> locMap)
    {
        var translated = locMap.GetValueOrDefault((entityType, entityId, field)) ?? string.Empty;
        var usingFallback = string.IsNullOrWhiteSpace(translated);
        rows.Add(new TranslationFieldPairDto(
            entityType,
            entityId,
            field,
            baseLocale,
            baseValue,
            targetLocale,
            translated,
            usingFallback ? baseValue : translated,
            usingFallback));
    }

    public Task<LocalizedText?> FindLocalizedTextAsync(string entityType, Guid entityId, string field, string locale, CancellationToken ct = default) =>
        dbContext.LocalizedTexts.FirstOrDefaultAsync(
            t => t.EntityType == entityType && t.EntityId == entityId && t.Field == field && t.Locale == locale,
            ct);

    public Task AddLocalizedTextAsync(LocalizedText entry, CancellationToken ct = default)
    {
        dbContext.LocalizedTexts.Add(entry);
        return Task.CompletedTask;
    }

    public Task RemoveLocalizedTextAsync(LocalizedText entry, CancellationToken ct = default)
    {
        dbContext.LocalizedTexts.Remove(entry);
        return Task.CompletedTask;
    }

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        await dbContext.SaveChangesAsync(ct);
        await cache.RemoveByTagAsync(ContentCacheKeys.CatalogTag, ct);
    }
}
