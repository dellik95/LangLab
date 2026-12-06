using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Taxonomy;

namespace LangLab.Content.Application.Taxonomy;

public sealed record ContentCategoryDto(Guid Id, string Slug, string Name, string Description, int DisplayOrder, int CourseCount);
public sealed record CreateCategoryRequest(string Name, string? Slug, string? Description, int DisplayOrder = 0);

public sealed record ContentTagDto(Guid Id, string Slug, string Name, int UsageCount);
public sealed record CreateTagRequest(string Name, string? Slug);
public sealed record AssignTagRequest(string EntityType, Guid EntityId, Guid TagId);
public sealed record AssignCourseCategoryRequest(Guid CourseId, Guid? CategoryId);

public sealed record TranslationFieldPairDto(
    string EntityType,
    Guid EntityId,
    string Field,
    string BaseLocale,
    string BaseValue,
    string TargetLocale,
    string TranslatedValue,
    string EffectiveValue,
    bool UsingFallback);

public sealed record UpsertTranslationRequest(
    string EntityType,
    Guid EntityId,
    string Field,
    string Locale,
    string? Value);

public sealed record CourseTaxonomySummaryDto(
    Guid CourseId,
    string Title,
    string Summary,
    string TargetLanguage,
    string Status,
    Guid? CategoryId,
    string? CategorySlug,
    string? CategoryName,
    IReadOnlyList<ContentTagDto> Tags);

public interface ITaxonomyRepository
{
    Task<IReadOnlyList<ContentCategoryDto>> ListCategoriesAsync(CancellationToken ct = default);
    Task<ContentCategory?> FindCategoryByIdAsync(Guid id, CancellationToken ct = default);
    Task<ContentCategory?> FindCategoryBySlugAsync(string slug, CancellationToken ct = default);
    Task AddCategoryAsync(ContentCategory category, CancellationToken ct = default);
    Task RemoveCategoryAsync(ContentCategory category, CancellationToken ct = default);

    Task<IReadOnlyList<ContentTagDto>> ListTagsAsync(CancellationToken ct = default);
    Task<ContentTag?> FindTagByIdAsync(Guid id, CancellationToken ct = default);
    Task<ContentTag?> FindTagBySlugAsync(string slug, CancellationToken ct = default);
    Task AddTagAsync(ContentTag tag, CancellationToken ct = default);
    Task RemoveTagAsync(ContentTag tag, CancellationToken ct = default);

    Task<bool> HasTagLinkAsync(string entityType, Guid entityId, Guid tagId, CancellationToken ct = default);
    Task AddTagLinkAsync(ContentTagLink link, CancellationToken ct = default);
    Task RemoveTagLinkAsync(string entityType, Guid entityId, Guid tagId, CancellationToken ct = default);
    Task<IReadOnlyList<ContentTagDto>> GetEntityTagsAsync(string entityType, Guid entityId, CancellationToken ct = default);

    Task SetCourseCategoryAsync(Guid courseId, Guid? categoryId, DateTimeOffset nowUtc, CancellationToken ct = default);
    Task<IReadOnlyList<CourseTaxonomySummaryDto>> SearchCoursesByTaxonomyAsync(
        string? categorySlug,
        string? tagSlug,
        string? locale,
        bool publishedOnly,
        CancellationToken ct = default);

    Task<IReadOnlyList<TranslationFieldPairDto>> GetCourseTranslationsAsync(
        Guid? courseId,
        string targetLocale,
        CancellationToken ct = default);
    Task<LocalizedText?> FindLocalizedTextAsync(string entityType, Guid entityId, string field, string locale, CancellationToken ct = default);
    Task AddLocalizedTextAsync(LocalizedText entry, CancellationToken ct = default);
    Task RemoveLocalizedTextAsync(LocalizedText entry, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}

public sealed class TaxonomyLocalizationHandler(
    ITaxonomyRepository repository,
    IClock clock)
{
    public Task<IReadOnlyList<ContentCategoryDto>> ListCategoriesAsync(CancellationToken ct = default) =>
        repository.ListCategoriesAsync(ct);

    public async Task<Outcome<ContentCategoryDto>> CreateCategoryAsync(CreateCategoryRequest request, CancellationToken ct = default)
    {
        ContentCategory entity;
        try
        {
            entity = ContentCategory.Create(request.Name, request.Slug, request.Description, request.DisplayOrder, clock.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("name", ex.Message);
        }

        var existing = await repository.FindCategoryBySlugAsync(entity.Slug, ct);
        if (existing is not null)
        {
            return new ContentCategoryDto(existing.Id, existing.Slug, existing.Name, existing.Description, existing.DisplayOrder, 0);
        }

        await repository.AddCategoryAsync(entity, ct);
        await repository.SaveChangesAsync(ct);
        return new ContentCategoryDto(entity.Id, entity.Slug, entity.Name, entity.Description, entity.DisplayOrder, 0);
    }

    public async Task<Outcome<bool>> DeleteCategoryAsync(Guid id, CancellationToken ct = default)
    {
        var existing = await repository.FindCategoryByIdAsync(id, ct);
        if (existing is null)
        {
            return (DomainFailure)new NotFoundFailure("Taxonomy.CategoryNotFound", "Category not found.");
        }

        await repository.RemoveCategoryAsync(existing, ct);
        await repository.SaveChangesAsync(ct);
        return true;
    }

    public Task<IReadOnlyList<ContentTagDto>> ListTagsAsync(CancellationToken ct = default) =>
        repository.ListTagsAsync(ct);

    public async Task<Outcome<ContentTagDto>> CreateTagAsync(CreateTagRequest request, CancellationToken ct = default)
    {
        ContentTag entity;
        try
        {
            entity = ContentTag.Create(request.Name, request.Slug, clock.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("name", ex.Message);
        }

        var existing = await repository.FindTagBySlugAsync(entity.Slug, ct);
        if (existing is not null)
        {
            return new ContentTagDto(existing.Id, existing.Slug, existing.Name, 0);
        }

        await repository.AddTagAsync(entity, ct);
        await repository.SaveChangesAsync(ct);
        return new ContentTagDto(entity.Id, entity.Slug, entity.Name, 0);
    }

    public async Task<Outcome<bool>> DeleteTagAsync(Guid id, CancellationToken ct = default)
    {
        var existing = await repository.FindTagByIdAsync(id, ct);
        if (existing is null)
        {
            return (DomainFailure)new NotFoundFailure("Taxonomy.TagNotFound", "Tag not found.");
        }

        await repository.RemoveTagAsync(existing, ct);
        await repository.SaveChangesAsync(ct);
        return true;
    }

    public async Task<Outcome<IReadOnlyList<ContentTagDto>>> AssignTagAsync(AssignTagRequest request, CancellationToken ct = default)
    {
        var tag = await repository.FindTagByIdAsync(request.TagId, ct);
        if (tag is null)
        {
            return (DomainFailure)new NotFoundFailure("Taxonomy.TagNotFound", "Tag not found.");
        }

        var normalizedType = ContentTagLink.NormalizeEntityType(request.EntityType);
        // Idempotent deduplication (#85 [H02]: re-attaching same tag keeps exactly 1 link)
        var exists = await repository.HasTagLinkAsync(normalizedType, request.EntityId, request.TagId, ct);
        if (!exists)
        {
            await repository.AddTagLinkAsync(ContentTagLink.Create(normalizedType, request.EntityId, request.TagId, clock.UtcNow), ct);
            await repository.SaveChangesAsync(ct);
        }

        return (await repository.GetEntityTagsAsync(normalizedType, request.EntityId, ct)).ToArray();
    }

    public async Task<IReadOnlyList<ContentTagDto>> RemoveTagAssignmentAsync(AssignTagRequest request, CancellationToken ct = default)
    {
        var normalizedType = ContentTagLink.NormalizeEntityType(request.EntityType);
        await repository.RemoveTagLinkAsync(normalizedType, request.EntityId, request.TagId, ct);
        await repository.SaveChangesAsync(ct);
        return await repository.GetEntityTagsAsync(normalizedType, request.EntityId, ct);
    }

    public async Task<Outcome<bool>> AssignCourseCategoryAsync(AssignCourseCategoryRequest request, CancellationToken ct = default)
    {
        if (request.CategoryId.HasValue)
        {
            var cat = await repository.FindCategoryByIdAsync(request.CategoryId.Value, ct);
            if (cat is null)
            {
                return (DomainFailure)new NotFoundFailure("Taxonomy.CategoryNotFound", "Category not found.");
            }
        }

        await repository.SetCourseCategoryAsync(request.CourseId, request.CategoryId, clock.UtcNow, ct);
        await repository.SaveChangesAsync(ct);
        return true;
    }

    public Task<IReadOnlyList<CourseTaxonomySummaryDto>> SearchCoursesAsync(
        string? categorySlug,
        string? tagSlug,
        string? locale,
        bool publishedOnly,
        CancellationToken ct = default) =>
        repository.SearchCoursesByTaxonomyAsync(categorySlug, tagSlug, locale, publishedOnly, ct);

    public Task<IReadOnlyList<TranslationFieldPairDto>> GetTranslationsAsync(
        Guid? courseId,
        string targetLocale,
        CancellationToken ct = default) =>
        repository.GetCourseTranslationsAsync(courseId, LocalizedText.NormalizeLocale(targetLocale), ct);

    public async Task<Outcome<TranslationFieldPairDto>> UpsertTranslationAsync(
        UpsertTranslationRequest request,
        CancellationToken ct = default)
    {
        var entityType = ContentTagLink.NormalizeEntityType(request.EntityType);
        var field = LocalizedText.NormalizeField(request.Field);
        var locale = LocalizedText.NormalizeLocale(request.Locale);
        var trimmed = (request.Value ?? string.Empty).Trim();

        var existing = await repository.FindLocalizedTextAsync(entityType, request.EntityId, field, locale, ct);
        if (string.IsNullOrEmpty(trimmed))
        {
            // Empty value clears override -> falls back to base locale (#85 [H02])
            if (existing is not null)
            {
                await repository.RemoveLocalizedTextAsync(existing, ct);
                await repository.SaveChangesAsync(ct);
            }
        }
        else if (existing is null)
        {
            await repository.AddLocalizedTextAsync(
                LocalizedText.Create(entityType, request.EntityId, field, locale, trimmed, clock.UtcNow),
                ct);
            await repository.SaveChangesAsync(ct);
        }
        else
        {
            existing.UpdateValue(trimmed, clock.UtcNow);
            await repository.SaveChangesAsync(ct);
        }

        var pairs = await repository.GetCourseTranslationsAsync(null, locale, ct);
        var match = pairs.FirstOrDefault(p => p.EntityType == entityType && p.EntityId == request.EntityId && p.Field == field);
        return match ?? new TranslationFieldPairDto(
            entityType,
            request.EntityId,
            field,
            "uk",
            string.Empty,
            locale,
            trimmed,
            trimmed,
            UsingFallback: string.IsNullOrEmpty(trimmed));
    }
}
