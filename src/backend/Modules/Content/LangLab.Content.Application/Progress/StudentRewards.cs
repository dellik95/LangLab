using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Progress;

using static RewardProjections;

public sealed class StudentRewards(
    IStudentProgressRepository repository,
    TimeProvider? timeProvider = null)
{
    internal const int SecondsPerMinute = (int)TimeSpan.SecondsPerMinute;
    internal readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    internal async Task<(int Xp, int Streak)> ReadTotalsAsync(Guid userId, LanguageCode language,
        StudentLearningPreferences preferences, CancellationToken ct)
    {
        var stats = await repository.FindUserLanguageStatsAsync(userId, language, ct);
        if (stats is null) return (0, 0);
        var today = StreakCalculator.ToLocalDate(_timeProvider.GetUtcNow(), NormalizeTimezone(preferences.Timezone));
        return (stats.TotalXp, StreakCalculator.ComputeEffectiveStreak(stats.LastActivityLocalDate,
            stats.CurrentStreak, stats.StreakFreezes, today));
    }

    internal async Task<(int XpAwarded, int DailyGoalBonusXp, int TotalXp, int CurrentStreak, bool Replayed)> StageRewardedActivityAsync(
        Guid userId,
        Guid? lessonId,
        string targetLanguageCode,
        XpEventType xpEventType,
        int xpAmount,
        string xpEventKey,
        string activityEventId,
        int durationSeconds,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken,
        string? payloadHash = null)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var timezone = NormalizeTimezone(preferences.Timezone);
        var localDate = StreakCalculator.ToLocalDate(nowUtc, timezone);
        var targetLanguage = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var dailyGoalPoints = preferences.DailyGoalPoints;
        var clampedDuration = Math.Clamp(durationSeconds, 0, ContentLimits.MaxActiveIntervalSeconds);

        var priorAward = await repository.GetAwardedXpAsync(userId, xpEventKey, cancellationToken);
        var alreadyRewarded = priorAward.HasValue;
        var stats = alreadyRewarded
            ? await repository.FindUserLanguageStatsAsync(userId, targetLanguage, cancellationToken)
            : await GetOrCreateStatsAsync(userId, targetLanguage, nowUtc, cancellationToken);
        if (stats is null) return (priorAward ?? 0, 0, 0, 0, alreadyRewarded);

        var xpAwarded = priorAward ?? 0;
        var dailyGoalBonusXp = 0;

        if (!alreadyRewarded)
        {
            var today = await repository.GetDailyXpAsync(userId, targetLanguage, localDate, cancellationToken);
            xpAwarded = xpAmount;
            var xpTx = XpTransaction.Create(
                userId,
                targetLanguage,
                xpEventType,
                xpAwarded,
                xpEventKey,
                localDate,
                timezone,
                nowUtc);
            await repository.AddXpTransactionAsync(xpTx, cancellationToken);
            stats.ApplyXp(xpAwarded, nowUtc);

            if (clampedDuration > 0)
            {
                stats.RecordStudyDuration(clampedDuration, nowUtc);
            }

            // The unique activity key must commit with its reward. A collision rolls both back.
            var activity = LearningActivity.Create(
                userId,
                lessonId,
                targetLanguage,
                LearningActivityKind.PracticeCompleted,
                nowUtc,
                localDate,
                timezone,
                clampedDuration,
                activityEventId,
                payloadHash);
            await repository.AddActivityAsync(activity, cancellationToken);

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
                today with { Earned = today.Earned + xpAwarded },
                dailyGoalPoints,
                stats,
                nowUtc,
                cancellationToken);
        }

        var effectiveStreak = StreakCalculator.ComputeEffectiveStreak(
            stats.LastActivityLocalDate,
            stats.CurrentStreak,
            stats.StreakFreezes,
            localDate);

        return (xpAwarded, dailyGoalBonusXp, stats.TotalXp, effectiveStreak, alreadyRewarded);
    }

    internal async Task<RewardsSummaryDto> BuildRewardsSummaryAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly todayLocalDate,
        int dailyGoalPoints,
        CancellationToken cancellationToken)
    {
        var stats = await repository.FindUserLanguageStatsAsync(userId, targetLanguage, cancellationToken);
        var today = await repository.GetDailyXpAsync(userId, targetLanguage, todayLocalDate, cancellationToken);

        var weekStart = todayLocalDate.AddDays(-(ContentLimits.DefaultDashboardPeriodDays - 1));
        var weeklyActiveDates = await repository.GetDistinctActivityLocalDatesInRangeAsync(
            userId,
            targetLanguage,
            weekStart,
            todayLocalDate,
            cancellationToken);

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
            today.Total,
            dailyGoalPoints,
            today.GoalMet(dailyGoalPoints),
            completedLessonsCount,
            (stats?.TotalStudySeconds ?? 0) / SecondsPerMinute);
    }

    internal async Task<UserLanguageStats> GetOrCreateStatsAsync(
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

    internal async Task<int> GetDistinctActiveDaysIncludingAsync(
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

    internal async Task<int> TryAwardDailyGoalAsync(
        Guid userId,
        Guid? lessonId,
        LanguageCode targetLanguage,
        DateOnly localDate,
        string timezone,
        DailyXp today,
        int dailyGoalPoints,
        UserLanguageStats stats,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        if (today.GoalBonus > 0 || today.Earned < dailyGoalPoints)
        {
            return 0;
        }

        var eventKey = $"daily-goal:{targetLanguage.Value}:{localDate:yyyy-MM-dd}";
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
        if (await repository.FindActivityAsync(userId, activityEventId, cancellationToken) is null)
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
}
