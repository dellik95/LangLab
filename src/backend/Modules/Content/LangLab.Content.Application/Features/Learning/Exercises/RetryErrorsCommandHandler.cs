using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Learning.Exercises.PracticeSessionMapping;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class RetryErrorsCommandHandler(
    IExerciseRepository repository,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<ExerciseSessionDto>> HandleAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var source = await repository.FindSessionByIdWithDetailsAsync(sessionId, cancellationToken);
        if (source is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.SessionNotFound, "Practice session not found.");
        }

        if (source.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.SessionForbidden, "You do not have access to this practice session.");
        }

        var missedItems = source.Items
            .OrderBy(i => i.Position)
            .Where(i => !i.IsAnswered || !i.IsCorrect || i.Score < 1.0)
            .ToArray();

        if (missedItems.Length == 0)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "sessionId",
                "This session has no errors to retry.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var retrySession = ExerciseSession.Create(
            userId,
            source.TargetLanguage,
            "retry-errors",
            nowUtc,
            source.LessonId,
            source.CourseSlug,
            sourceSessionId: source.Id);

        for (var i = 0; i < missedItems.Length; i++)
        {
            var srcItem = missedItems[i];
            retrySession.AddItem(
                srcItem.ExerciseId,
                srcItem.ExerciseVersion,
                srcItem.ExerciseType,
                srcItem.AccentPolicy,
                srcItem.PromptSnapshotJson,
                srcItem.AnswerKeySnapshotJson,
                position: i + 1);
        }

        await repository.AddSessionAsync(retrySession, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapSessionDto(retrySession);
    }
}
