using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Vocabulary.LearningPaths;

public sealed class EnrollInCourseCommandHandler(
    ILearningPathRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<CourseEnrollmentDto>> HandleAsync(
        Guid userId,
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        var course = await repository.FindPublishedCourseAsync(courseId, cancellationToken);
        if (course is null || course.Status != PublicationStatus.Published)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.CourseNotFound, "Course not found.");
        }

        var existing = await repository.FindEnrollmentAsync(userId, course.Id, cancellationToken);
        if (existing is not null)
        {
            return new CourseEnrollmentDto(
                existing.Id,
                course.Id,
                course.Slug,
                course.Title,
                course.TargetLanguage.Value,
                course.LevelCode,
                existing.StartedAtUtc,
                NewlyEnrolled: false);
        }

        var enrollment = CourseEnrollment.Create(userId, course.Id, _timeProvider.GetUtcNow());
        await repository.AddEnrollmentAsync(enrollment, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return new CourseEnrollmentDto(
            enrollment.Id,
            course.Id,
            course.Slug,
            course.Title,
            course.TargetLanguage.Value,
            course.LevelCode,
            enrollment.StartedAtUtc,
            NewlyEnrolled: true);
    }
}
