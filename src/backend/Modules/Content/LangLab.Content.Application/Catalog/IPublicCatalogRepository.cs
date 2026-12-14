using LangLab.Content.Application.AdminCourses;

namespace LangLab.Content.Application.Catalog;

public interface IPublicCatalogRepository
{
    Task<PagedPublicCatalogResponse> SearchPublishedAsync(
        CatalogCoursesQuery query,
        CancellationToken cancellationToken = default);

    Task<PublicCourseDetailDto?> FindPublishedBySlugAsync(
        string slug,
        string? locale = null,
        CancellationToken cancellationToken = default);
}
