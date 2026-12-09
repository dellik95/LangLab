using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Progress.StudentRewards;

namespace LangLab.Content.Application.Progress;

public sealed class CompleteLessonCommandHandler(
    IStudentProgressRepository repository,
    StudentRewards studentRewards)
{
    public async Task<Outcome<LessonCompletionResultDto>> HandleAsync(
        Guid userId,
        Guid lessonId,
        CompleteLessonRequest request,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        if (request.StateJson is not null && request.StateJson.Length > ContentLimits.MaxProgressStateJsonLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "stateJson",
                $"Progress payload must be at most {ContentLimits.MaxProgressStateJsonLength} characters.");
        }

        var meta = await repository.FindPublishedLessonMetaAsync(lessonId, cancellationToken);
        if (meta is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var nowUtc = studentRewards._timeProvider.GetUtcNow();
        var timezone = NormalizeTimezone(preferences.Timezone);
        var localDate = StreakCalculator.ToLocalDate(nowUtc, timezone);
        var targetLanguage = LanguageCode.FromTrusted(meta.TargetLanguage);
        var dailyGoalMinutes = NormalizeDailyGoal(preferences.DailyMinutes);

        var clampedDuration = Math.Clamp(request.ActiveDurationSec, 0, ContentLimits.MaxActiveIntervalSeconds);
        var progress = await repository.FindLessonProgressAsync(userId, lessonId, cancellationToken);
        bool newlyCompleted;

        if (progress is null)
        {
            progress = LessonProgress.Create(
                userId,
                lessonId,
                ContentLimits.MaxProgressPercent,
                isCompleted: true,
                stateJson: request.StateJson ?? "{}",
                nowUtc,
                request.LastSectionId,
                clampedDuration);
            await repository.AddLessonProgressAsync(progress, cancellationToken);
            newlyCompleted = true;
        }
        else
        {
            newlyCompleted = progress.Update(
                ContentLimits.MaxProgressPercent,
                isCompleted: true,
                stateJson: request.StateJson ?? string.Empty,
                nowUtc,
                request.LastSectionId,
                clampedDuration);
        }

        var stats = await studentRewards.GetOrCreateStatsAsync(userId, targetLanguage, nowUtc, cancellationToken);
        var completionEventKey = $"lesson-complete:{lessonId:D}";
        var alreadyRewarded = await repository.HasXpTransactionAsync(userId, completionEventKey, cancellationToken);

        var xpAwarded = 0;
        var dailyGoalBonusXp = 0;

        if (!alreadyRewarded)
        {
            xpAwarded = XpRulesV1.LessonCompletedXp;
            var xpTx = XpTransaction.Create(
                userId,
                targetLanguage,
                XpEventType.LessonCompleted,
                xpAwarded,
                completionEventKey,
                localDate,
                timezone,
                nowUtc);
            await repository.AddXpTransactionAsync(xpTx, cancellationToken);

            stats.ApplyXp(xpAwarded, nowUtc);
            stats.IncrementCompletedLessons(nowUtc);

            if (clampedDuration > 0)
            {
                stats.RecordStudyDuration(clampedDuration, nowUtc);
            }

            var activityEventId = NormalizeEventId(request.EventId) ?? $"complete:{userId:N}:{lessonId:N}";
            if (!await repository.HasActivityEventAsync(activityEventId, cancellationToken))
            {
                var activity = LearningActivity.Create(
                    userId,
                    lessonId,
                    targetLanguage,
                    LearningActivityKind.LessonCompleted,
                    nowUtc,
                    localDate,
                    timezone,
                    clampedDuration,
                    activityEventId);
                await repository.AddActivityAsync(activity, cancellationToken);
            }

            var activeDatesLast7 = await studentRewards.GetDistinctActiveDaysIncludingAsync(
                userId,
                targetLanguage,
                localDate,
                cancellationToken);
            stats.ApplyStreakUpdate(localDate, activeDatesLast7, nowUtc);

            var priorTodaySeconds = await repository.GetStudySecondsOnLocalDateAsync(
                userId,
                targetLanguage,
                localDate,
                cancellationToken);
            dailyGoalBonusXp = await studentRewards.TryAwardDailyGoalAsync(
                userId,
                lessonId,
                targetLanguage,
                localDate,
                timezone,
                priorTodaySeconds + clampedDuration,
                dailyGoalMinutes,
                stats,
                nowUtc,
                cancellationToken);
        }
        else if (clampedDuration > 0)
        {
            var eventId = NormalizeEventId(request.EventId);
            var duplicate = eventId is not null && await repository.HasActivityEventAsync(eventId, cancellationToken);
            if (!duplicate)
            {
                var activity = LearningActivity.Create(
                    userId,
                    lessonId,
                    targetLanguage,
                    LearningActivityKind.LessonStudy,
                    nowUtc,
                    localDate,
                    timezone,
                    clampedDuration,
                    eventId ?? $"study:{userId:N}:{lessonId:N}:{Guid.CreateVersion7():N}");
                await repository.AddActivityAsync(activity, cancellationToken);
                stats.RecordStudyDuration(clampedDuration, nowUtc);
            }
        }

        await repository.SaveChangesAsync(cancellationToken);

        var effectiveStreak = StreakCalculator.ComputeEffectiveStreak(
            stats.LastActivityLocalDate,
            stats.CurrentStreak,
            stats.StreakFreezes,
            localDate);

        return new LessonCompletionResultDto(
            progress.LessonId,
            progress.ProgressPercent,
            progress.IsCompleted,
            newlyCompleted || !alreadyRewarded,
            xpAwarded,
            dailyGoalBonusXp,
            stats.TotalXp,
            effectiveStreak,
            stats.LongestStreak,
            stats.StreakFreezes,
            progress.UpdatedAtUtc,
            progress.CompletedAtUtc);
    }
}
