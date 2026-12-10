using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Catalog.LessonPlayerMapping;

namespace LangLab.Content.Application.Catalog;

public sealed class SaveProgressCommandHandler(
    ILessonPlayerRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<LessonProgressDto>> HandleAsync(
        Guid userId,
        Guid lessonId,
        SaveLessonProgressRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.StateJson.Length > ContentLimits.MaxProgressStateJsonLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "stateJson",
                $"Progress payload must be at most {ContentLimits.MaxProgressStateJsonLength} characters.");
        }

        var course = await repository.FindPublishedCourseContainingLessonAsync(lessonId, cancellationToken);
        if (course is null || course.Status != PublicationStatus.Published)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var saved = await repository.UpsertLessonProgressAsync(
            userId,
            lessonId,
            request.ProgressPercent,
            request.IsCompleted,
            request.StateJson,
            _timeProvider.GetUtcNow(),
            request.LastSectionId,
            request.ResetTrainer,
            cancellationToken);

        return ToDto(saved);
    }
}
