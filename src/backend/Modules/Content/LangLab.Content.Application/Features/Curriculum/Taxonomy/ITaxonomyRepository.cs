using LangLab.Content.Domain.Taxonomy;

namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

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

    Task<TranslationSource?> FindTranslationSourceAsync(string type, Guid id, CancellationToken ct);
    Task<IReadOnlyList<TranslationFieldPairDto>> GetCourseTranslationsAsync(
        Guid? courseId,
        string targetLocale,
        CancellationToken ct = default);
    Task<LocalizedText?> FindLocalizedTextAsync(string entityType, Guid entityId, string field, string locale, CancellationToken ct = default);
    Task AddLocalizedTextAsync(LocalizedText entry, CancellationToken ct = default);
    Task RemoveLocalizedTextAsync(LocalizedText entry, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
