using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Progress;

public sealed class StudentRewards(
    IStudentProgressRepository repository,
    TimeProvider? timeProvider = null)
{
    internal const int SecondsPerMinute = (int)TimeSpan.SecondsPerMinute;
    internal readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    internal async Task<(int XpAwarded, int DailyGoalBonusXp, int TotalXp, int CurrentStreak)> RecordRewardedActivityAsync(
        Guid userId,
        Guid? lessonId,
        string targetLanguageCode,
        XpEventType xpEventType,
        int xpAmount,
        string xpEventKey,
        string activityEventId,
        int durationSeconds,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var timezone = NormalizeTimezone(preferences.Timezone);
        var localDate = StreakCalculator.ToLocalDate(nowUtc, timezone);
        var targetLanguage = LanguageCode.FromTrusted(NormalizeLanguage(targetLanguageCode));
        var dailyGoalMinutes = NormalizeDailyGoal(preferences.DailyMinutes);
        var clampedDuration = Math.Clamp(durationSeconds, 0, ContentLimits.MaxActiveIntervalSeconds);

        var stats = await GetOrCreateStatsAsync(userId, targetLanguage, nowUtc, cancellationToken);
        var alreadyRewarded = await repository.HasXpTransactionAsync(userId, xpEventKey, cancellationToken);

        var xpAwarded = 0;
        var dailyGoalBonusXp = 0;

        if (!alreadyRewarded)
        {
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

            if (await repository.FindActivityAsync(userId, activityEventId, cancellationToken) is null)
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

    internal async Task<RewardsSummaryDto> BuildRewardsSummaryAsync(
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
        var dailyGoalMetToday = todaySeconds >= dailyGoalMinutes * SecondsPerMinute ||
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
            todaySeconds / SecondsPerMinute,
            dailyGoalMinutes,
            dailyGoalMetToday,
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
        int totalTodaySeconds,
        int dailyGoalMinutes,
        UserLanguageStats stats,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        if (totalTodaySeconds < dailyGoalMinutes * SecondsPerMinute)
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

    internal static (IReadOnlyList<CourseProgressItemDto> Courses, NextLessonRecommendationDto? Recommendation)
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

    internal static IReadOnlyList<WeeklyActivityDayDto> BuildActivitySeries(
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

            var studyMinutes = dayStats.StudySeconds / SecondsPerMinute;
            var goalMet = dayStats.HasGoalMetEvent || dayStats.StudySeconds >= dailyGoalMinutes * SecondsPerMinute;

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

    internal static IReadOnlyList<RecentActivityItemDto> MapRecentActivity(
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
                Math.Max(a.DurationSec > 0 ? 1 : 0, a.DurationSec / SecondsPerMinute),
                xpDelta,
                a.OccurredAtUtc);
        }).ToArray();
    }

    internal static int ComputePercent(int completed, int total)
    {
        if (total <= 0)
        {
            return 0;
        }

        var pct = (int)Math.Round((completed * 100.0) / total, MidpointRounding.AwayFromZero);
        return Math.Clamp(pct, ContentLimits.MinProgressPercent, ContentLimits.MaxProgressPercent);
    }

    internal static string ToDayKey(DayOfWeek dayOfWeek) => dayOfWeek switch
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

    internal static string NormalizeTimezone(string? timezone) =>
        string.IsNullOrWhiteSpace(timezone) ? "UTC" : timezone.Trim();

    internal static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();

    internal static int NormalizeDailyGoal(int minutes) =>
        minutes > 0 ? minutes : ContentLimits.DefaultDailyGoalMinutes;

    internal static string? NormalizeEventId(string? eventId)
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
