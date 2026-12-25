using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Catalog;

public sealed class GetCourseProgressQueryHandler(ILessonPlayerRepository repository)
{
    public async Task<Outcome<CourseProgressSummaryDto>> HandleAsync(
        Guid userId,
        string courseSlug,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindPublishedCourseBySlugAsync(courseSlug, cancellationToken);
        if (course is null || course.Status != PublicationStatus.Published)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var visibleLessonIds = course.Modules
            .Where(m => m.Status == PublicationStatus.Published)
            .SelectMany(m => m.Lessons.Where(l => l.Status == PublicationStatus.Published))
            .Select(l => l.Id)
            .ToHashSet();

        var completedIds = (await repository.FindCompletedLessonIdsForCourseAsync(userId, course.Id, cancellationToken))
            .Where(visibleLessonIds.Contains)
            .ToArray();

        var totalLessons = visibleLessonIds.Count;
        var percent = totalLessons == 0
            ? 0
            : (int)Math.Round((completedIds.Length * 100.0) / totalLessons, MidpointRounding.AwayFromZero);

        return new CourseProgressSummaryDto(
            course.Id,
            course.Slug,
            totalLessons,
            completedIds.Length,
            Math.Clamp(percent, ContentLimits.MinProgressPercent, ContentLimits.MaxProgressPercent),
            completedIds);
    }
}
