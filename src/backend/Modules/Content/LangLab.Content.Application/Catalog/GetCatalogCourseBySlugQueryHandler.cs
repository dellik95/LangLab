using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Catalog;

public sealed class GetCatalogCourseBySlugQueryHandler(IPublicCatalogRepository repository)
{
    public async Task<Outcome<PublicCourseDetailDto>> HandleAsync(
        string slug,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var normalized = slug.Trim().ToLowerInvariant();
        var course = await repository.FindPublishedBySlugAsync(normalized, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        return course;
    }
}
