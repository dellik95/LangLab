using LangLab.Content.Domain.Taxonomy;

namespace LangLab.Content.Application.Taxonomy;

public sealed record TranslationSource(string Locale, string Title, string Summary, string? Program = null)
{
    public const string Course = "Course";
    public const string Module = "Module";
    public const string Lesson = "Lesson";
    public const string TitleField = "title";
    public const string SummaryField = "summary";
    public const string ProgramField = "program";

    public TranslationFieldPairDto Pair(string type, Guid id, string field, string locale, string? translation)
    {
        var source = field switch
        {
            TitleField => Title,
            SummaryField => Summary,
            ProgramField when type == Course => Program ?? string.Empty,
            _ => throw new ArgumentOutOfRangeException(nameof(field))
        };
        var fallback = string.IsNullOrWhiteSpace(translation);
        return new(type, id, field, Locale, source, locale, translation ?? string.Empty,
            fallback ? source : translation!, fallback);
    }
}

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
