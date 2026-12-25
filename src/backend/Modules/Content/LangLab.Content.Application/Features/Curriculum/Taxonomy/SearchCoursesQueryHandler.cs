
namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class SearchCoursesQueryHandler(ITaxonomyRepository repository)
{
    public Task<IReadOnlyList<CourseTaxonomySummaryDto>> HandleAsync(
        string? categorySlug,
        string? tagSlug,
        string? locale,
        bool publishedOnly,
        CancellationToken ct = default) =>
        repository.SearchCoursesByTaxonomyAsync(categorySlug, tagSlug, locale, publishedOnly, ct);
}
