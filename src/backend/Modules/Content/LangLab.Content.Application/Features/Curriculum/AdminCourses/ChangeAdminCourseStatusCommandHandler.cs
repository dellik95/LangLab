using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Features.Curriculum.AdminCourses.AdminCoursesRules;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class ChangeAdminCourseStatusCommandHandler(IAdminContentRepository repository)
{
    public async Task<Outcome<AdminCourseDetailDto>> HandleAsync(
        Guid courseId,
        ChangeCourseStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindCourseWithTreeAsync(courseId, cancellationToken);
        if (course is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var hasVisibleLesson = request.TargetStatus == PublicationStatus.Published &&
            await repository.HasPublishedVisibleLessonAsync(courseId, cancellationToken);

        CommandOutcome statusOutcome = request.TargetStatus switch
        {
            PublicationStatus.Published => course.Publish(hasVisibleLesson, request.ExpectedVersion),
            PublicationStatus.Archived => course.Archive(request.ExpectedVersion),
            PublicationStatus.Draft => course.MoveToDraft(request.ExpectedVersion),
            _ => (DomainFailure)ValidationFailure.ForField(FieldNames.TargetStatus, "Unsupported publication status.")
        };

        if (statusOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        await repository.SaveChangesAsync(cancellationToken);
        await repository.InvalidateCatalogCacheAsync(cancellationToken);
        return MapDetail(course);
    }
}
