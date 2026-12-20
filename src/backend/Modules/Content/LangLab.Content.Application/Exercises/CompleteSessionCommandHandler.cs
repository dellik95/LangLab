using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Progress;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Exercises;

public sealed class CompleteSessionCommandHandler(
    IExerciseRepository repository,
    StudentRewards rewards,
    IStudentProgressRepository progress,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<CompleteSessionResponse>> HandleAsync(
        Guid userId,
        Guid sessionId,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        for (var attempt = 0; attempt < ContentLimits.ProgressWriteAttempts; attempt++)
        {
            var result = await StageAsync(userId, sessionId, preferences, cancellationToken);
            if (result.Value is DomainFailure || await progress.TrySaveProgressAsync(cancellationToken))
                return result;
        }

        return (DomainFailure)new ConflictFailure(ContentErrorCodes.ProgressConcurrent, "Progress changed. Retry with the same session.");
    }

    private async Task<Outcome<CompleteSessionResponse>> StageAsync(
        Guid userId, Guid sessionId, StudentLearningPreferences preferences, CancellationToken cancellationToken)
    {
        var session = await repository.FindSessionByIdWithDetailsAsync(sessionId, cancellationToken);
        if (session is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.SessionNotFound, "Practice session not found.");
        }

        if (session.UserId != userId)
        {
            return (DomainFailure)new ForbiddenFailure(ContentErrorCodes.SessionForbidden, "You do not have access to this practice session.");
        }

        var nowUtc = _timeProvider.GetUtcNow();
        var items = session.Items.ToArray();
        var total = items.Length;
        var correctCount = items.Count(i => i.IsAnswered && i.IsCorrect);
        var errorCount = items.Count(i => !i.IsAnswered || !i.IsCorrect);
        var totalScoreSum = items.Sum(i => i.IsAnswered ? i.Score : 0.0);
        var scorePercent = total == 0
            ? 0
            : Math.Clamp((int)Math.Round((totalScoreSum * 100.0) / total, MidpointRounding.AwayFromZero), 0, 100);

        var durationSeconds = (int)Math.Clamp(((session.CompletedAtUtc ?? nowUtc) - session.StartedAtUtc).TotalSeconds, 0, ContentLimits.MaxActiveIntervalSeconds);

        if (session.Status == ExerciseSessionStatus.Completed)
        {
            var (xp, streak) = await rewards.ReadTotalsAsync(userId, session.TargetLanguage, preferences, cancellationToken);
            return new CompleteSessionResponse(session.Id, session.Status, total, session.CorrectItems, session.ScorePercent,
                errorCount, session.XpAwarded, 0, xp, streak, durationSeconds, session.CompletedAtUtc ?? nowUtc);
        }

        var (xpAwarded, dailyGoalBonus, totalXp, currentStreak, _) =
            await rewards.StageRewardedActivityAsync(
                userId,
                session.LessonId,
                session.TargetLanguage.Value,
                XpEventType.PracticeCompleted,
                XpRulesV1.PracticeCompletedXp,
                $"practice-complete:{session.Id:D}",
                $"practice:{userId:N}:{session.Id:N}",
                durationSeconds,
                preferences,
                cancellationToken);

        session.Complete(correctCount, scorePercent, xpAwarded, nowUtc);

        return new CompleteSessionResponse(
            session.Id,
            session.Status,
            total,
            session.CorrectItems,
            session.ScorePercent,
            errorCount,
            session.XpAwarded,
            dailyGoalBonus,
            totalXp,
            currentStreak,
            durationSeconds,
            session.CompletedAtUtc ?? nowUtc);
    }
}
