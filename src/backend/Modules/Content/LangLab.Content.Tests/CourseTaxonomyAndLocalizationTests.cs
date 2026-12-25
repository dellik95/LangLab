using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Features.Curriculum.Taxonomy;
using LangLab.Content.Domain.Taxonomy;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class CourseTaxonomyAndLocalizationTests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow => now; }

    private sealed class FakeTaxonomyRepository : ITaxonomyRepository
    {
        public List<ContentCategory> Categories { get; } = [];
        public List<ContentTag> Tags { get; } = [];
        public List<ContentTagLink> TagLinks { get; } = [];
        public Dictionary<Guid, Guid?> CourseCategories { get; } = [];
        public List<LocalizedText> Localized { get; } = [];
        public List<(Guid Id, string Title, string Summary, string Lang, bool Published)> Courses { get; } = [];

        public Task<IReadOnlyList<ContentCategoryDto>> ListCategoriesAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ContentCategoryDto>>(
                Categories.Select(c => new ContentCategoryDto(c.Id, c.Slug, c.Name, c.Description, c.DisplayOrder, 0)).ToArray());

        public Task<ContentCategory?> FindCategoryByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Categories.FirstOrDefault(c => c.Id == id));
        public Task<ContentCategory?> FindCategoryBySlugAsync(string slug, CancellationToken ct = default) =>
            Task.FromResult(Categories.FirstOrDefault(c => c.Slug == slug));
        public Task AddCategoryAsync(ContentCategory category, CancellationToken ct = default) { Categories.Add(category); return Task.CompletedTask; }
        public Task RemoveCategoryAsync(ContentCategory category, CancellationToken ct = default) { Categories.Remove(category); return Task.CompletedTask; }

        public Task<IReadOnlyList<ContentTagDto>> ListTagsAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ContentTagDto>>(Tags.Select(t => new ContentTagDto(t.Id, t.Slug, t.Name, 0)).ToArray());
        public Task<ContentTag?> FindTagByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Tags.FirstOrDefault(t => t.Id == id));
        public Task<ContentTag?> FindTagBySlugAsync(string slug, CancellationToken ct = default) =>
            Task.FromResult(Tags.FirstOrDefault(t => t.Slug == slug));
        public Task AddTagAsync(ContentTag tag, CancellationToken ct = default) { Tags.Add(tag); return Task.CompletedTask; }
        public Task RemoveTagAsync(ContentTag tag, CancellationToken ct = default) { Tags.Remove(tag); return Task.CompletedTask; }

        public Task<bool> HasTagLinkAsync(string entityType, Guid entityId, Guid tagId, CancellationToken ct = default) =>
            Task.FromResult(TagLinks.Any(l => l.EntityType == entityType && l.EntityId == entityId && l.TagId == tagId));
        public Task AddTagLinkAsync(ContentTagLink link, CancellationToken ct = default) { TagLinks.Add(link); return Task.CompletedTask; }
        public Task RemoveTagLinkAsync(string entityType, Guid entityId, Guid tagId, CancellationToken ct = default)
        {
            TagLinks.RemoveAll(l => l.EntityType == entityType && l.EntityId == entityId && l.TagId == tagId);
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<ContentTagDto>> GetEntityTagsAsync(string entityType, Guid entityId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ContentTagDto>>(
                TagLinks.Where(l => l.EntityType == entityType && l.EntityId == entityId)
                    .Select(l => Tags.First(t => t.Id == l.TagId))
                    .Select(t => new ContentTagDto(t.Id, t.Slug, t.Name, 1))
                    .ToArray());

        public Task SetCourseCategoryAsync(Guid courseId, Guid? categoryId, DateTimeOffset nowUtc, CancellationToken ct = default)
        {
            CourseCategories[courseId] = categoryId;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<CourseTaxonomySummaryDto>> SearchCoursesByTaxonomyAsync(string? categorySlug, string? tagSlug, string? locale, bool publishedOnly, CancellationToken ct = default)
        {
            var result = Courses
                .Where(c => !publishedOnly || c.Published)
                .Select(c =>
                {
                    var catId = CourseCategories.GetValueOrDefault(c.Id);
                    var cat = catId.HasValue ? Categories.FirstOrDefault(x => x.Id == catId) : null;
                    var tags = TagLinks.Where(l => l.EntityType == "Course" && l.EntityId == c.Id)
                        .Select(l => Tags.First(t => t.Id == l.TagId))
                        .Select(t => new ContentTagDto(t.Id, t.Slug, t.Name, 1)).ToArray();
                    return new CourseTaxonomySummaryDto(c.Id, c.Title, c.Summary, c.Lang, c.Published ? "Published" : "Draft", cat?.Id, cat?.Slug, cat?.Name, tags);
                })
                .Where(x => string.IsNullOrWhiteSpace(categorySlug) || x.CategorySlug == categorySlug)
                .Where(x => string.IsNullOrWhiteSpace(tagSlug) || x.Tags.Any(t => t.Slug == tagSlug))
                .ToArray();
            return Task.FromResult<IReadOnlyList<CourseTaxonomySummaryDto>>(result);
        }

        public Task<TranslationSource?> FindTranslationSourceAsync(string type, Guid id, CancellationToken ct) =>
            Task.FromResult(Courses.Where(c => c.Id == id && type == TranslationSource.Course)
                .Select(c => new TranslationSource("uk", c.Title, c.Summary)).SingleOrDefault());

        public Task<IReadOnlyList<TranslationFieldPairDto>> GetCourseTranslationsAsync(Guid? courseId, string targetLocale, CancellationToken ct = default)
        {
            var list = Courses.Select(c =>
            {
                var tr = Localized.FirstOrDefault(x => x.EntityType == "Course" && x.EntityId == c.Id && x.Field == "title" && x.Locale == targetLocale)?.Value ?? string.Empty;
                return new TranslationFieldPairDto("Course", c.Id, "title", "uk", c.Title, targetLocale, tr, string.IsNullOrWhiteSpace(tr) ? c.Title : tr, string.IsNullOrWhiteSpace(tr));
            }).ToArray();
            return Task.FromResult<IReadOnlyList<TranslationFieldPairDto>>(list);
        }

        public Task<LocalizedText?> FindLocalizedTextAsync(string entityType, Guid entityId, string field, string locale, CancellationToken ct = default) =>
            Task.FromResult(Localized.FirstOrDefault(t => t.EntityType == entityType && t.EntityId == entityId && t.Field == field && t.Locale == locale));
        public Task AddLocalizedTextAsync(LocalizedText entry, CancellationToken ct = default) { Localized.Add(entry); return Task.CompletedTask; }
        public Task RemoveLocalizedTextAsync(LocalizedText entry, CancellationToken ct = default) { Localized.Remove(entry); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task Taxonomy_DeduplicatesTagAssignment_FiltersPublishedByCategory_AndFallsBackWhenTranslationEmpty()
    {
        var repo = new FakeTaxonomyRepository();
        var courseId = Guid.NewGuid();
        repo.Courses.Add((courseId, "Іспанська A1", "Базовий курс", "es", true));
        var createCategoryCommand = new CreateCategoryCommandHandler(repo, new FixedClock(DateTimeOffset.UtcNow));
        var createTagCommand = new CreateTagCommandHandler(repo, new FixedClock(DateTimeOffset.UtcNow));
        var assignTagCommand = new AssignTagCommandHandler(repo, new FixedClock(DateTimeOffset.UtcNow));
        var assignCourseCategoryCommand = new AssignCourseCategoryCommandHandler(repo, new FixedClock(DateTimeOffset.UtcNow));
        var searchCoursesQuery = new SearchCoursesQueryHandler(repo);
        var upsertTranslationCommand = new UpsertTranslationCommandHandler(repo, new FixedClock(DateTimeOffset.UtcNow));

        var cat = (ContentCategoryDto)(await createCategoryCommand.HandleAsync(new CreateCategoryRequest("Travel", "travel", "Travel Spanish"))).Value!;
        var tag = (ContentTagDto)(await createTagCommand.HandleAsync(new CreateTagRequest("Cafe", "cafe"))).Value!;

        // Re-attaching the same tag must preserve exactly 1 link (#85 [H02])
        await assignTagCommand.HandleAsync(new AssignTagRequest("Course", courseId, tag.Id));
        var tagsAfterDuplicate = (IReadOnlyList<ContentTagDto>)(await assignTagCommand.HandleAsync(new AssignTagRequest("Course", courseId, tag.Id))).Value!;
        Assert.Single(tagsAfterDuplicate);
        Assert.Single(repo.TagLinks);

        await assignCourseCategoryCommand.HandleAsync(new AssignCourseCategoryRequest(courseId, cat.Id));
        var found = await searchCoursesQuery.HandleAsync("travel", "cafe", "en", publishedOnly: true);
        Assert.Single(found);

        // Upsert EN translation -> returns translated value; clearing it -> falls back to base uk value
        var translated = (TranslationFieldPairDto)(await upsertTranslationCommand.HandleAsync(new UpsertTranslationRequest("Course", courseId, "title", "en", "Spanish A1"))).Value!;
        Assert.Equal("Spanish A1", translated.EffectiveValue);
        Assert.False(translated.UsingFallback);

        var cleared = (TranslationFieldPairDto)(await upsertTranslationCommand.HandleAsync(new UpsertTranslationRequest("Course", courseId, "title", "en", "   "))).Value!;
        Assert.Equal("Іспанська A1", cleared.EffectiveValue);
        Assert.True(cleared.UsingFallback);
    }
}
