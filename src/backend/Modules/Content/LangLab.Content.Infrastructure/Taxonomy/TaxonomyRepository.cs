using LangLab.Content.Application.Features.Curriculum.Taxonomy;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Taxonomy;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Languages;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Taxonomy;

public sealed class TaxonomyRepository(ContentDbContext dbContext, CatalogCache cache) : ITaxonomyRepository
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

        var courses = await coursesQuery.OrderBy(c => c.Title).ThenBy(c => c.Id).ToListAsync(ct);
        var courseIds = courses.Select(c => c.Id).ToArray();
        var categories = await dbContext.ContentCategories.AsNoTracking().ToDictionaryAsync(c => c.Id, ct);
        var catLinks = await dbContext.ContentCategoryLinks.AsNoTracking().ToDictionaryAsync(l => l.CourseId, l => l.CategoryId, ct);
        var tagsById = await dbContext.ContentTags.AsNoTracking().ToDictionaryAsync(t => t.Id, ct);
        var tagLinks = await dbContext.ContentTagLinks.AsNoTracking()
            .Where(l => l.EntityType == "Course")
            .ToListAsync(ct);

        var targetLocale = string.IsNullOrWhiteSpace(locale) ? null : LocalizedText.NormalizeLocale(locale);
        var localized = targetLocale is not null
            ? await dbContext.LocalizedTexts.AsNoTracking()
                .Where(t => t.EntityType == TranslationSource.Course && t.Locale == targetLocale && courseIds.Contains(t.EntityId))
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

    private const int EditorCourseLimit = 20;
    private const int EditorLessonPreview = 12;

    public Task<TranslationSource?> FindTranslationSourceAsync(string type, Guid id, CancellationToken ct) =>
        type switch
        {
            TranslationSource.Course => dbContext.Courses.AsNoTracking().Where(c => c.Id == id)
                .Select(c => new TranslationSource(c.InstructionLocale, c.Title, c.Summary, c.Program)).SingleOrDefaultAsync(ct),
            TranslationSource.Module => (from m in dbContext.Modules.AsNoTracking()
                join c in dbContext.Courses on m.CourseId equals c.Id
                where m.Id == id
                select new TranslationSource(c.InstructionLocale, m.Title, m.Summary, null)).SingleOrDefaultAsync(ct),
            TranslationSource.Lesson => (from l in dbContext.Lessons.AsNoTracking()
                join m in dbContext.Modules on l.ModuleId equals m.Id
                join c in dbContext.Courses on m.CourseId equals c.Id
                where l.Id == id
                select new TranslationSource(c.InstructionLocale, l.Title, l.Summary, null)).SingleOrDefaultAsync(ct),
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

    public async Task<IReadOnlyList<TranslationFieldPairDto>> GetCourseTranslationsAsync(
        Guid? courseId, string targetLocale, CancellationToken ct = default)
    {
        var courses = await dbContext.Courses.AsNoTracking().Where(c => courseId == null || c.Id == courseId)
            .OrderBy(c => c.Title).ThenBy(c => c.Id).Take(EditorCourseLimit)
            .Select(c => new { c.Id, c.Title, c.Summary, c.InstructionLocale, c.Program }).ToListAsync(ct);
        var courseIds = courses.Select(c => c.Id).ToArray();
        var modules = await dbContext.Modules.AsNoTracking().Where(m => courseIds.Contains(m.CourseId))
            .OrderBy(m => m.Position).ThenBy(m => m.Id)
            .Select(m => new { m.Id, m.CourseId, m.Title, m.Summary }).ToListAsync(ct);
        var lessons = await dbContext.Courses.AsNoTracking().Where(c => courseIds.Contains(c.Id))
            .SelectMany(c => c.Modules.SelectMany(m => m.Lessons.Select(l => new
                { l.Id, l.ModuleId, l.Title, l.Summary, l.Position, ModulePosition = m.Position }))
                .OrderBy(l => l.ModulePosition).ThenBy(l => l.ModuleId).ThenBy(l => l.Position).ThenBy(l => l.Id)
                .Take(courseId.HasValue ? int.MaxValue : EditorLessonPreview)).ToListAsync(ct);

        var ids = courseIds.Concat(modules.Select(m => m.Id)).Concat(lessons.Select(l => l.Id)).ToArray();
        var localized = await dbContext.LocalizedTexts.AsNoTracking()
            .Where(t => t.Locale == targetLocale && ids.Contains(t.EntityId))
            .Select(t => new { t.EntityType, t.EntityId, t.Field, t.Value }).ToListAsync(ct);
        var map = localized.ToDictionary(t => (t.EntityType, t.EntityId, t.Field), t => t.Value);
        var rows = new List<TranslationFieldPairDto>();
        void Add(string type, Guid id, TranslationSource source)
        {
            void Field(string field) => rows.Add(source.Pair(type, id, field, targetLocale, map.GetValueOrDefault((type, id, field))));
            Field(TranslationSource.TitleField);
            Field(TranslationSource.SummaryField);
            if (source.Program is not null) Field(TranslationSource.ProgramField);
        }

        var modulesByCourse = modules.ToLookup(m => m.CourseId);
        var lessonsByModule = lessons.ToLookup(l => l.ModuleId);
        foreach (var c in courses)
        {
            Add(TranslationSource.Course, c.Id, new(c.InstructionLocale, c.Title, c.Summary, c.Program));
            foreach (var m in modulesByCourse[c.Id])
            {
                Add(TranslationSource.Module, m.Id, new(c.InstructionLocale, m.Title, m.Summary));
                foreach (var l in lessonsByModule[m.Id].OrderBy(l => l.Position).ThenBy(l => l.Id))
                    Add(TranslationSource.Lesson, l.Id, new(c.InstructionLocale, l.Title, l.Summary));
            }
        }
        return rows;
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
        await cache.InvalidateAsync();
    }
}
