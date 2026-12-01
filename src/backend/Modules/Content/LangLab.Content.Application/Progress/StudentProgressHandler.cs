using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Progress;

public sealed class StudentProgressHandler(
    IStudentProgressRepository repository,
    TimeProvider? timeProvider = null)
{
    private const int RecentDashboardActivityLimit = 5;
    private const int RecentProgressActivityLimit = 10;

    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<LessonPositionResultDto>> RecordPositionAsync(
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

        var nowUtc = _timeProvider.GetUtcNow();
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

            var stats = await GetOrCreateStatsAsync(userId, targetLanguage, nowUtc, cancellationToken);
            stats.RecordStudyDuration(effectiveAddedSeconds, nowUtc);

            var activeDatesLast7 = await GetDistinctActiveDaysIncludingAsync(
                userId,
                targetLanguage,
                localDate,
                cancellationToken);
            stats.ApplyStreakUpdate(localDate, activeDatesLast7, nowUtc);

            dailyGoalBonusXp = await TryAwardDailyGoalAsync(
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

    public async Task<Outcome<LessonCompletionResultDto>> CompleteLessonAsync(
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

        var nowUtc = _timeProvider.GetUtcNow();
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

        var stats = await GetOrCreateStatsAsync(userId, targetLanguage, nowUtc, cancellationToken);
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

            var activeDatesLast7 = await GetDistinctActiveDaysIncludingAsync(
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
            dailyGoalBonusXp = await TryAwardDailyGoalAsync(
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

    public async Task<(int XpAwarded, int DailyGoalBonusXp, int TotalXp, int CurrentStreak)> RecordPracticeCompletionAsync(
        Guid userId,
        Guid sessionId,
        Guid? lessonId,
        string targetLanguageCode,
        int durationSeconds,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var timezone = NormalizeTimezone(preferences.Timezone);
        var localDate = StreakCalculator.ToLocalDate(nowUtc, timezone);
        var targetLanguage = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var dailyGoalMinutes = NormalizeDailyGoal(preferences.DailyMinutes);
        var clampedDuration = Math.Clamp(durationSeconds, 0, ContentLimits.MaxActiveIntervalSeconds);

        var stats = await GetOrCreateStatsAsync(userId, targetLanguage, nowUtc, cancellationToken);
        var eventKey = $"practice-complete:{sessionId:D}";
        var alreadyRewarded = await repository.HasXpTransactionAsync(userId, eventKey, cancellationToken);

        var xpAwarded = 0;
        var dailyGoalBonusXp = 0;

        if (!alreadyRewarded)
        {
            xpAwarded = XpRulesV1.PracticeCompletedXp;
            var xpTx = XpTransaction.Create(
                userId,
                targetLanguage,
                XpEventType.PracticeCompleted,
                xpAwarded,
                eventKey,
                localDate,
                timezone,
                nowUtc);
            await repository.AddXpTransactionAsync(xpTx, cancellationToken);
            stats.ApplyXp(xpAwarded, nowUtc);

            if (clampedDuration > 0)
            {
                stats.RecordStudyDuration(clampedDuration, nowUtc);
            }

            var activityEventId = $"practice:{userId:N}:{sessionId:N}";
            if (!await repository.HasActivityEventAsync(activityEventId, cancellationToken))
            {
                var activity = LearningActivity.Create(
                    userId,
                    lessonId,
                    targetLanguage,
                    LearningActivityKind.PracticeCompleted,
                    nowUtc,
                    localDate,
                    timezone,
                    clampedDuration,
                    activityEventId);
                await repository.AddActivityAsync(activity, cancellationToken);
            }

            var activeDatesLast7 = await GetDistinctActiveDaysIncludingAsync(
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
            dailyGoalBonusXp = await TryAwardDailyGoalAsync(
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

            await repository.SaveChangesAsync(cancellationToken);
        }

        var effectiveStreak = StreakCalculator.ComputeEffectiveStreak(
            stats.LastActivityLocalDate,
            stats.CurrentStreak,
            stats.StreakFreezes,
            localDate);

        return (xpAwarded, dailyGoalBonusXp, stats.TotalXp, effectiveStreak);
    }

    public async Task<(int XpAwarded, int DailyGoalBonusXp, int TotalXp, int CurrentStreak)> RecordSrsSessionCompletionAsync(
        Guid userId,
        string sessionKey,
        string targetLanguageCode,
        int durationSeconds,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var timezone = NormalizeTimezone(preferences.Timezone);
        var localDate = StreakCalculator.ToLocalDate(nowUtc, timezone);
        var targetLanguage = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var dailyGoalMinutes = NormalizeDailyGoal(preferences.DailyMinutes);
        var clampedDuration = Math.Clamp(durationSeconds, 0, ContentLimits.MaxActiveIntervalSeconds);

        var stats = await GetOrCreateStatsAsync(userId, targetLanguage, nowUtc, cancellationToken);
        var normalizedKey = string.IsNullOrWhiteSpace(sessionKey) ? Guid.CreateVersion7().ToString("N") : sessionKey.Trim();
        var eventKey = $"srs-session:{normalizedKey}";
        var alreadyRewarded = await repository.HasXpTransactionAsync(userId, eventKey, cancellationToken);

        var xpAwarded = 0;
        var dailyGoalBonusXp = 0;

        if (!alreadyRewarded)
        {
            xpAwarded = XpRulesV1.SrsSessionCompletedXp;
            var xpTx = XpTransaction.Create(
                userId,
                targetLanguage,
                XpEventType.SrsSessionCompleted,
                xpAwarded,
                eventKey,
                localDate,
                timezone,
                nowUtc);
            await repository.AddXpTransactionAsync(xpTx, cancellationToken);
            stats.ApplyXp(xpAwarded, nowUtc);

            if (clampedDuration > 0)
            {
                stats.RecordStudyDuration(clampedDuration, nowUtc);
            }

            var activityEventId = $"srs:{userId:N}:{normalizedKey}";
            if (!await repository.HasActivityEventAsync(activityEventId, cancellationToken))
            {
                var activity = LearningActivity.Create(
                    userId,
                    lessonId: null,
                    targetLanguage,
                    LearningActivityKind.PracticeCompleted,
                    nowUtc,
                    localDate,
                    timezone,
                    clampedDuration,
                    activityEventId);
                await repository.AddActivityAsync(activity, cancellationToken);
            }

            var activeDatesLast7 = await GetDistinctActiveDaysIncludingAsync(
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
            dailyGoalBonusXp = await TryAwardDailyGoalAsync(
                userId,
                lessonId: null,
                targetLanguage,
                localDate,
                timezone,
                priorTodaySeconds + clampedDuration,
                dailyGoalMinutes,
                stats,
                nowUtc,
                cancellationToken);

            await repository.SaveChangesAsync(cancellationToken);
        }

        var effectiveStreak = StreakCalculator.ComputeEffectiveStreak(
            stats.LastActivityLocalDate,
            stats.CurrentStreak,
            stats.StreakFreezes,
            localDate);

        return (xpAwarded, dailyGoalBonusXp, stats.TotalXp, effectiveStreak);
    }

    public async Task<RewardsSummaryDto> GetRewardsSummaryAsync(
        Guid userId,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var timezone = NormalizeTimezone(preferences.Timezone);
        var localDate = StreakCalculator.ToLocalDate(nowUtc, timezone);
        var targetLanguage = LanguageCode.FromTrusted(NormalizeLanguage(preferences.ActiveTargetLanguage));
        var dailyGoalMinutes = NormalizeDailyGoal(preferences.DailyMinutes);

        return await BuildRewardsSummaryAsync(
            userId,
            targetLanguage,
            localDate,
            dailyGoalMinutes,
            cancellationToken);
    }

    public async Task<DashboardDto> GetDashboardAsync(
        Guid userId,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var timezone = NormalizeTimezone(preferences.Timezone);
        var todayLocalDate = StreakCalculator.ToLocalDate(nowUtc, timezone);
        var targetLanguage = LanguageCode.FromTrusted(NormalizeLanguage(preferences.ActiveTargetLanguage));
        var dailyGoalMinutes = NormalizeDailyGoal(preferences.DailyMinutes);

        var rewards = await BuildRewardsSummaryAsync(
            userId,
            targetLanguage,
            todayLocalDate,
            dailyGoalMinutes,
            cancellationToken);

        var publishedLessons = await repository.GetPublishedLessonsByLanguageAsync(targetLanguage, cancellationToken);
        var lessonIds = publishedLessons.Select(l => l.LessonId).ToArray();
        var progresses = lessonIds.Length == 0
            ? []
            : await repository.GetUserLessonProgressesAsync(userId, lessonIds, cancellationToken);

        var progressByLessonId = progresses.ToDictionary(p => p.LessonId);

        var (courses, recommendation) = BuildCoursesAndRecommendation(publishedLessons, progressByLessonId);

        var fromDate = todayLocalDate.AddDays(-(ContentLimits.DefaultDashboardPeriodDays - 1));
        var activities = await repository.GetActivitiesInRangeAsync(userId, targetLanguage, fromDate, todayLocalDate, cancellationToken);
        var xpTransactions = await repository.GetXpTransactionsInRangeAsync(userId, targetLanguage, fromDate, todayLocalDate, cancellationToken);
        var weeklyActivity = BuildActivitySeries(fromDate, ContentLimits.DefaultDashboardPeriodDays, activities, xpTransactions, dailyGoalMinutes);

        var recentRaw = await repository.GetRecentActivitiesAsync(userId, targetLanguage, RecentDashboardActivityLimit, cancellationToken);
        var recentActivity = MapRecentActivity(recentRaw, publishedLessons);

        return new DashboardDto(
            targetLanguage.Value,
            rewards,
            recommendation,
            weeklyActivity,
            courses,
            recentActivity);
    }

    public async Task<StudentProgressOverviewDto> GetProgressOverviewAsync(
        Guid userId,
        int? requestedPeriodDays,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var timezone = NormalizeTimezone(preferences.Timezone);
        var todayLocalDate = StreakCalculator.ToLocalDate(nowUtc, timezone);
        var targetLanguage = LanguageCode.FromTrusted(NormalizeLanguage(preferences.ActiveTargetLanguage));
        var dailyGoalMinutes = NormalizeDailyGoal(preferences.DailyMinutes);
        var periodDays = Math.Clamp(
            requestedPeriodDays ?? ContentLimits.DefaultDashboardPeriodDays,
            1,
            ContentLimits.MaxProgressPeriodDays);

        var rewards = await BuildRewardsSummaryAsync(
            userId,
            targetLanguage,
            todayLocalDate,
            dailyGoalMinutes,
            cancellationToken);

        var publishedLessons = await repository.GetPublishedLessonsByLanguageAsync(targetLanguage, cancellationToken);
        var lessonIds = publishedLessons.Select(l => l.LessonId).ToArray();
        var progresses = lessonIds.Length == 0
            ? []
            : await repository.GetUserLessonProgressesAsync(userId, lessonIds, cancellationToken);
        var progressByLessonId = progresses.ToDictionary(p => p.LessonId);

        var (courses, nextGoal) = BuildCoursesAndRecommendation(publishedLessons, progressByLessonId);

        var totalPublishedLessons = publishedLessons.Count;
        var totalCompletedPublished = publishedLessons.Count(l =>
            progressByLessonId.TryGetValue(l.LessonId, out var p) && p.IsCompleted);
        var overallPercent = ComputePercent(totalCompletedPublished, totalPublishedLessons);

        var fromDate = todayLocalDate.AddDays(-(periodDays - 1));
        var activities = await repository.GetActivitiesInRangeAsync(userId, targetLanguage, fromDate, todayLocalDate, cancellationToken);
        var xpTransactions = await repository.GetXpTransactionsInRangeAsync(userId, targetLanguage, fromDate, todayLocalDate, cancellationToken);
        var series = BuildActivitySeries(fromDate, periodDays, activities, xpTransactions, dailyGoalMinutes);

        var completedLessonsInPeriod = activities.Count(a => a.Kind == LearningActivityKind.LessonCompleted);
        var studyMinutesInPeriod = activities.Sum(a => a.DurationSec) / 60;
        var xpInPeriod = xpTransactions.Sum(x => x.Delta);

        var skills = BuildSkillProgress(publishedLessons, progressByLessonId);

        var recentRaw = await repository.GetRecentActivitiesAsync(userId, targetLanguage, RecentProgressActivityLimit, cancellationToken);
        var recentActivity = MapRecentActivity(recentRaw, publishedLessons);

        return new StudentProgressOverviewDto(
            targetLanguage.Value,
            periodDays,
            rewards,
            overallPercent,
            totalPublishedLessons,
            completedLessonsInPeriod,
            studyMinutesInPeriod,
            xpInPeriod,
            series,
            skills,
            courses,
            recentActivity,
            nextGoal);
    }

    private async Task<RewardsSummaryDto> BuildRewardsSummaryAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly todayLocalDate,
        int dailyGoalMinutes,
        CancellationToken cancellationToken)
    {
        var stats = await repository.FindUserLanguageStatsAsync(userId, targetLanguage, cancellationToken);
        var todaySeconds = await repository.GetStudySecondsOnLocalDateAsync(
            userId,
            targetLanguage,
            todayLocalDate,
            cancellationToken);

        var weekStart = todayLocalDate.AddDays(-(ContentLimits.DefaultDashboardPeriodDays - 1));
        var weeklyActiveDates = await repository.GetDistinctActivityLocalDatesInRangeAsync(
            userId,
            targetLanguage,
            weekStart,
            todayLocalDate,
            cancellationToken);

        var dailyGoalEventKey = $"daily-goal:{targetLanguage.Value}:{todayLocalDate:yyyy-MM-dd}";
        var dailyGoalMetToday = todaySeconds >= dailyGoalMinutes * 60 ||
            await repository.HasXpTransactionAsync(userId, dailyGoalEventKey, cancellationToken);

        var effectiveStreak = stats is null
            ? 0
            : StreakCalculator.ComputeEffectiveStreak(
                stats.LastActivityLocalDate,
                stats.CurrentStreak,
                stats.StreakFreezes,
                todayLocalDate);

        var authoritativeCompletedCount = await repository.GetCompletedLessonsCountForLanguageAsync(
            userId,
            targetLanguage,
            cancellationToken);
        var completedLessonsCount = Math.Max(stats?.CompletedLessonsCount ?? 0, authoritativeCompletedCount);

        return new RewardsSummaryDto(
            targetLanguage.Value,
            stats?.TotalXp ?? 0,
            effectiveStreak,
            stats?.LongestStreak ?? 0,
            stats?.StreakFreezes ?? 0,
            ContentLimits.MaxStreakFreezes,
            weeklyActiveDates.Count,
            ContentLimits.WeeklyDaysForFreezeReward,
            todaySeconds / 60,
            dailyGoalMinutes,
            dailyGoalMetToday,
            completedLessonsCount,
            (stats?.TotalStudySeconds ?? 0) / 60);
    }

    private async Task<UserLanguageStats> GetOrCreateStatsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        var stats = await repository.FindUserLanguageStatsAsync(userId, targetLanguage, cancellationToken);
        if (stats is not null)
        {
            return stats;
        }

        stats = UserLanguageStats.Create(userId, targetLanguage, nowUtc);
        await repository.AddUserLanguageStatsAsync(stats, cancellationToken);
        return stats;
    }

    private async Task<int> GetDistinctActiveDaysIncludingAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly localDate,
        CancellationToken cancellationToken)
    {
        var windowStart = localDate.AddDays(-(ContentLimits.DefaultDashboardPeriodDays - 1));
        var dates = await repository.GetDistinctActivityLocalDatesInRangeAsync(
            userId,
            targetLanguage,
            windowStart,
            localDate,
            cancellationToken);
        var set = dates.ToHashSet();
        set.Add(localDate);
        return set.Count;
    }

    private async Task<int> TryAwardDailyGoalAsync(
        Guid userId,
        Guid? lessonId,
        LanguageCode targetLanguage,
        DateOnly localDate,
        string timezone,
        int totalTodaySeconds,
        int dailyGoalMinutes,
        UserLanguageStats stats,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        if (totalTodaySeconds < dailyGoalMinutes * 60)
        {
            return 0;
        }

        var eventKey = $"daily-goal:{targetLanguage.Value}:{localDate:yyyy-MM-dd}";
        if (await repository.HasXpTransactionAsync(userId, eventKey, cancellationToken))
        {
            return 0;
        }

        var bonus = XpRulesV1.DailyGoalMetXp;
        var xpTx = XpTransaction.Create(
            userId,
            targetLanguage,
            XpEventType.DailyGoalMet,
            bonus,
            eventKey,
            localDate,
            timezone,
            nowUtc);
        await repository.AddXpTransactionAsync(xpTx, cancellationToken);
        stats.ApplyXp(bonus, nowUtc);

        var activityEventId = $"daily-goal:{userId:N}:{targetLanguage.Value}:{localDate:yyyyMMdd}";
        if (!await repository.HasActivityEventAsync(activityEventId, cancellationToken))
        {
            var activity = LearningActivity.Create(
                userId,
                lessonId,
                targetLanguage,
                LearningActivityKind.DailyGoalMet,
                nowUtc,
                localDate,
                timezone,
                durationSec: 0,
                activityEventId);
            await repository.AddActivityAsync(activity, cancellationToken);
        }

        return bonus;
    }

    private static (IReadOnlyList<CourseProgressItemDto> Courses, NextLessonRecommendationDto? Recommendation)
        BuildCoursesAndRecommendation(
            IReadOnlyList<PublishedLessonMeta> publishedLessons,
            IReadOnlyDictionary<Guid, LessonProgress> progressByLessonId)
    {
        if (publishedLessons.Count == 0)
        {
            return ([], null);
        }

        var courseGroups = publishedLessons
            .GroupBy(l => l.CourseId)
            .Select(group =>
            {
                var ordered = group
                    .OrderBy(l => l.ModulePosition)
                    .ThenBy(l => l.LessonPosition)
                    .ToArray();

                var first = ordered[0];
                var total = ordered.Length;
                var completed = ordered.Count(l =>
                    progressByLessonId.TryGetValue(l.LessonId, out var p) && p.IsCompleted);
                var percent = ComputePercent(completed, total);

                DateTimeOffset? lastActivity = ordered
                    .Select(l => progressByLessonId.TryGetValue(l.LessonId, out var p) ? (DateTimeOffset?)p.UpdatedAtUtc : null)
                    .Where(dt => dt.HasValue)
                    .OrderByDescending(dt => dt!.Value)
                    .FirstOrDefault();

                var nextLesson = ordered.FirstOrDefault(l =>
                    !progressByLessonId.TryGetValue(l.LessonId, out var p) || !p.IsCompleted)
                    ?? ordered[^1];

                return new
                {
                    Ordered = ordered,
                    NextLesson = nextLesson,
                    HasIncomplete = completed < total,
                    LastActivity = lastActivity,
                    Item = new CourseProgressItemDto(
                        first.CourseId,
                        first.CourseSlug,
                        first.CourseTitle,
                        first.CourseLevelCode,
                        first.CourseCoverUrl,
                        total,
                        completed,
                        percent,
                        lastActivity,
                        nextLesson.LessonId)
                };
            })
            .OrderByDescending(g => g.LastActivity.HasValue)
            .ThenByDescending(g => g.LastActivity)
            .ThenBy(g => g.Item.LevelCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Item.Title, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var selectedGroup = courseGroups.FirstOrDefault(g => g.LastActivity.HasValue && g.HasIncomplete)
            ?? courseGroups.FirstOrDefault(g => g.HasIncomplete)
            ?? courseGroups.First();

        var targetLesson = selectedGroup.NextLesson;
        progressByLessonId.TryGetValue(targetLesson.LessonId, out var targetProgress);

        var recommendation = new NextLessonRecommendationDto(
            selectedGroup.Item.CourseId,
            selectedGroup.Item.Slug,
            selectedGroup.Item.Title,
            selectedGroup.Item.LevelCode,
            targetLesson.ModuleId,
            targetLesson.ModuleTitle,
            targetLesson.LessonId,
            targetLesson.LessonTitle,
            targetProgress?.LastSectionId,
            targetProgress?.ProgressPercent ?? 0,
            selectedGroup.Item.ProgressPercent,
            selectedGroup.Item.CompletedLessons,
            selectedGroup.Item.TotalLessons);

        return (courseGroups.Select(g => g.Item).ToArray(), recommendation);
    }

    private static IReadOnlyList<WeeklyActivityDayDto> BuildActivitySeries(
        DateOnly fromDate,
        int periodDays,
        IReadOnlyList<LearningActivity> activities,
        IReadOnlyList<XpTransaction> xpTransactions,
        int dailyGoalMinutes)
    {
        var activityByDate = activities
            .GroupBy(a => a.LocalDate)
            .ToDictionary(
                g => g.Key,
                g => (
                    StudySeconds: g.Sum(x => x.DurationSec),
                    LessonsCompleted: g.Count(x => x.Kind == LearningActivityKind.LessonCompleted),
                    HasGoalMetEvent: g.Any(x => x.Kind == LearningActivityKind.DailyGoalMet)));

        var xpByDate = xpTransactions
            .GroupBy(x => x.LocalDate)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Delta));

        var series = new List<WeeklyActivityDayDto>(periodDays);
        for (var i = 0; i < periodDays; i++)
        {
            var date = fromDate.AddDays(i);
            activityByDate.TryGetValue(date, out var dayStats);
            xpByDate.TryGetValue(date, out var xp);

            var studyMinutes = dayStats.StudySeconds / 60;
            var goalMet = dayStats.HasGoalMetEvent || dayStats.StudySeconds >= dailyGoalMinutes * 60;

            series.Add(new WeeklyActivityDayDto(
                date,
                ToDayKey(date.DayOfWeek),
                studyMinutes,
                dayStats.LessonsCompleted,
                xp,
                goalMet));
        }

        return series;
    }

    private static IReadOnlyList<SkillProgressDto> BuildSkillProgress(
        IReadOnlyList<PublishedLessonMeta> lessons,
        IReadOnlyDictionary<Guid, LessonProgress> progressByLessonId)
    {
        var skillDefs = new (string Key, string[] SectionTypes)[]
        {
            ("reading", ["dialogue", "reading", "culture", "intro", "theory"]),
            ("writing", ["sentenceBuilder", "sentence-builder", "writing", "fillBlank"]),
            ("grammar", ["grammar", "table", "rule", "pronunciation", "alphabet"]),
            ("vocabulary", ["vocabulary", "flashcards", "phrasebook"]),
            ("listening", ["audio", "dialogue", "pronunciation", "alphabet", "listening"]),
            ("practice", ["quiz", "wordMatch", "word-match", "sentenceBuilder", "practice"])
        };

        var lessonSections = lessons.ToDictionary(
            l => l.LessonId,
            l => ExtractSectionTokens(l.ContentJson));

        var result = new List<SkillProgressDto>(skillDefs.Length);
        foreach (var (key, types) in skillDefs)
        {
            var matching = lessons
                .Where(l => lessonSections[l.LessonId].Overlaps(types))
                .ToArray();

            var pool = matching.Length > 0 ? matching : lessons.ToArray();
            var targetCount = pool.Length;
            if (targetCount == 0)
            {
                result.Add(new SkillProgressDto(key, 0, 0, 0));
                continue;
            }

            var completedCount = pool.Count(l =>
                progressByLessonId.TryGetValue(l.LessonId, out var p) && p.IsCompleted);

            var weightedSum = pool.Sum(l =>
                progressByLessonId.TryGetValue(l.LessonId, out var p)
                    ? (p.IsCompleted ? 100 : p.ProgressPercent)
                    : 0);
            var percent = (int)Math.Round(weightedSum / (double)targetCount, MidpointRounding.AwayFromZero);

            result.Add(new SkillProgressDto(
                key,
                Math.Clamp(percent, ContentLimits.MinProgressPercent, ContentLimits.MaxProgressPercent),
                completedCount,
                targetCount));
        }

        return result;
    }

    private static HashSet<string> ExtractSectionTokens(string? contentJson)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(contentJson))
        {
            return tokens;
        }

        try
        {
            using var doc = JsonDocument.Parse(contentJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return tokens;
            }

            if (doc.RootElement.TryGetProperty("sections", out var sections) && sections.ValueKind == JsonValueKind.Array)
            {
                foreach (var section in sections.EnumerateArray())
                {
                    if (section.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String)
                    {
                        var val = typeProp.GetString();
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            tokens.Add(val);
                        }
                    }

                    if (section.TryGetProperty("kind", out var kindProp) && kindProp.ValueKind == JsonValueKind.String)
                    {
                        var val = kindProp.GetString();
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            tokens.Add(val);
                        }
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed handbook JSON when computing skill breakdown
        }

        return tokens;
    }

    private static IReadOnlyList<RecentActivityItemDto> MapRecentActivity(
        IReadOnlyList<LearningActivity> activities,
        IReadOnlyList<PublishedLessonMeta> publishedLessons)
    {
        var metaByLessonId = publishedLessons.ToDictionary(l => l.LessonId);

        return activities.Select(a =>
        {
            PublishedLessonMeta? meta = null;
            if (a.LessonId is { } lid)
            {
                metaByLessonId.TryGetValue(lid, out meta);
            }
            var xpDelta = a.Kind switch
            {
                LearningActivityKind.LessonCompleted => XpRulesV1.LessonCompletedXp,
                LearningActivityKind.PracticeCompleted => XpRulesV1.PracticeCompletedXp,
                LearningActivityKind.DailyGoalMet => XpRulesV1.DailyGoalMetXp,
                _ => 0
            };

            return new RecentActivityItemDto(
                a.Id,
                a.LessonId,
                meta?.LessonTitle ?? string.Empty,
                meta?.CourseTitle ?? string.Empty,
                a.Kind.ToString(),
                Math.Max(a.DurationSec > 0 ? 1 : 0, a.DurationSec / 60),
                xpDelta,
                a.OccurredAtUtc);
        }).ToArray();
    }

    private static int ComputePercent(int completed, int total)
    {
        if (total <= 0)
        {
            return 0;
        }

        var pct = (int)Math.Round((completed * 100.0) / total, MidpointRounding.AwayFromZero);
        return Math.Clamp(pct, ContentLimits.MinProgressPercent, ContentLimits.MaxProgressPercent);
    }

    private static string ToDayKey(DayOfWeek dayOfWeek) => dayOfWeek switch
    {
        DayOfWeek.Monday => "mon",
        DayOfWeek.Tuesday => "tue",
        DayOfWeek.Wednesday => "wed",
        DayOfWeek.Thursday => "thu",
        DayOfWeek.Friday => "fri",
        DayOfWeek.Saturday => "sat",
        DayOfWeek.Sunday => "sun",
        _ => "mon"
    };

    private static string NormalizeTimezone(string? timezone) =>
        string.IsNullOrWhiteSpace(timezone) ? "UTC" : timezone.Trim();

    private static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();

    private static int NormalizeDailyGoal(int minutes) =>
        minutes > 0 ? minutes : ContentLimits.DefaultDailyGoalMinutes;

    private static string? NormalizeEventId(string? eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
        {
            return null;
        }

        var trimmed = eventId.Trim();
        return trimmed.Length <= ContentLimits.EventIdMaxLength
            ? trimmed
            : trimmed[..ContentLimits.EventIdMaxLength];
    }
}
