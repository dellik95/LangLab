using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Progress.StudentRewards;

namespace LangLab.Content.Application.Progress;

public sealed class RecordPositionCommandHandler(
    IStudentProgressRepository repository,
    StudentRewards studentRewards)
{
    public async Task<Outcome<LessonPositionResultDto>> HandleAsync(
        Guid userId,
        Guid lessonId,
        RecordLessonPositionRequest request,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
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
        var normalizedEventId = NormalizeEventId(request.EventId);
        var duplicateEvent = normalizedEventId is not null &&
            await repository.HasActivityEventAsync(normalizedEventId, cancellationToken);

        var progress = await repository.FindLessonProgressAsync(userId, lessonId, cancellationToken);
        if (progress is null)
        {
            progress = LessonProgress.Create(
                userId,
                lessonId,
                request.ProgressPercent ?? 0,
                isCompleted: false,
                stateJson: "{}",
                nowUtc,
                request.LastSectionId,
                duplicateEvent ? 0 : clampedDuration);
            await repository.AddLessonProgressAsync(progress, cancellationToken);
        }
        else
        {
            progress.Update(
                request.ProgressPercent ?? progress.ProgressPercent,
                isCompleted: false,
                stateJson: string.Empty,
                nowUtc,
                request.LastSectionId,
                duplicateEvent ? 0 : clampedDuration);
        }

        var dailyGoalBonusXp = 0;
        var priorTodaySeconds = await repository.GetStudySecondsOnLocalDateAsync(
            userId,
            targetLanguage,
            localDate,
            cancellationToken);

        var effectiveAddedSeconds = duplicateEvent ? 0 : clampedDuration;
        var updatedTodaySeconds = priorTodaySeconds + effectiveAddedSeconds;

        if (!duplicateEvent && effectiveAddedSeconds > 0)
        {
            var eventId = normalizedEventId ?? $"pos:{userId:N}:{lessonId:N}:{Guid.CreateVersion7():N}";
            var activity = LearningActivity.Create(
                userId,
                lessonId,
                targetLanguage,
                LearningActivityKind.LessonStudy,
                nowUtc,
                localDate,
                timezone,
                effectiveAddedSeconds,
                eventId);
            await repository.AddActivityAsync(activity, cancellationToken);

            var stats = await studentRewards.GetOrCreateStatsAsync(userId, targetLanguage, nowUtc, cancellationToken);
            stats.RecordStudyDuration(effectiveAddedSeconds, nowUtc);

            var activeDatesLast7 = await studentRewards.GetDistinctActiveDaysIncludingAsync(
                userId,
                targetLanguage,
                localDate,
                cancellationToken);
            stats.ApplyStreakUpdate(localDate, activeDatesLast7, nowUtc);

            dailyGoalBonusXp = await studentRewards.TryAwardDailyGoalAsync(
                userId,
                lessonId,
                targetLanguage,
                localDate,
                timezone,
                updatedTodaySeconds,
                dailyGoalMinutes,
                stats,
                nowUtc,
                cancellationToken);
        }

        await repository.SaveChangesAsync(cancellationToken);

        var todayMinutes = updatedTodaySeconds / 60;
        return new LessonPositionResultDto(
            progress.LessonId,
            progress.ProgressPercent,
            progress.IsCompleted,
            progress.LastSectionId,
            progress.ActiveDurationSec,
            todayMinutes,
            updatedTodaySeconds >= dailyGoalMinutes * 60,
            dailyGoalBonusXp,
            progress.UpdatedAtUtc);
    }
}
