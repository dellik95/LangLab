using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Curriculum.Catalog;

public sealed class GetCatalogCourseBySlugQueryHandler(
    IPublicCatalogRepository repository,
    IUserSessionAccessor? userSession = null)
{
    public async Task<Outcome<PublicCourseDetailDto>> HandleAsync(
        string slug,
        CancellationToken cancellationToken = default,
        string? locale = null)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var normalized = slug.Trim().ToLowerInvariant();
        var effectiveLocale = !string.IsNullOrWhiteSpace(locale)
            ? locale.Trim().ToLowerInvariant()
            : userSession?.Current.UiLocale;
        var course = await repository.FindPublishedBySlugAsync(normalized, effectiveLocale, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        return course;
    }
}
