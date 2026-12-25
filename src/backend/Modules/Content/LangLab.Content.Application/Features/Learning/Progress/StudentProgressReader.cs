using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Learning.Progress.RewardProjections;

namespace LangLab.Content.Application.Features.Learning.Progress;

public sealed class StudentProgressReader(IStudentProgressRepository repository, TimeProvider? clock = null)
{
    internal async Task<ProgressReport> ReadReportAsync(
        Guid userId, StudentLearningPreferences preferences, int periodDays, int recentLimit, bool includeContent, CancellationToken ct)
    {
        var language = LanguageCode.FromTrusted(NormalizeLanguage(preferences.ActiveTargetLanguage));
        var today = StreakCalculator.ToLocalDate((clock ?? TimeProvider.System).GetUtcNow(), NormalizeTimezone(preferences.Timezone));
        var start = today.AddDays(1 - periodDays);
        var lessons = await repository.GetProgressLessonsAsync(userId, language, includeContent, ct);
        var (courses, next) = BuildCoursesAndRecommendation(lessons);
        // A short chart must still include the full streak week in the rewards summary.
        var from = today.AddDays(1 - Math.Max(periodDays, ContentLimits.DefaultDashboardPeriodDays));
        var days = (await repository.GetProgressDaysAsync(userId, language, from, today, ct)).ToDictionary(d => d.Date);
        var stats = await repository.FindUserLanguageStatsAsync(userId, language, ct);
        var rewards = Summary(language, today, preferences.DailyGoalPoints, stats, days, courses.Sum(c => c.CompletedLessons));
        var series = BuildActivitySeries(start, periodDays, days, preferences.DailyGoalPoints);
        var recent = await repository.GetRecentActivitiesAsync(userId, language, recentLimit, ct);
        var studySeconds = days.Values.Where(d => d.Date >= start).Sum(d => d.StudySeconds);
        return new ProgressReport(rewards, lessons, courses, next, series, MapRecentActivity(recent, lessons),
            studySeconds / SecondsPerMinute);
    }

    internal async Task<RewardsSummaryDto> ReadRewardsAsync(Guid userId, StudentLearningPreferences preferences, CancellationToken ct)
    {
        var language = LanguageCode.FromTrusted(NormalizeLanguage(preferences.ActiveTargetLanguage));
        var today = StreakCalculator.ToLocalDate((clock ?? TimeProvider.System).GetUtcNow(), NormalizeTimezone(preferences.Timezone));
        var from = today.AddDays(1 - ContentLimits.DefaultDashboardPeriodDays);
        var days = (await repository.GetProgressDaysAsync(userId, language, from, today, ct)).ToDictionary(d => d.Date);
        var stats = await repository.FindUserLanguageStatsAsync(userId, language, ct);
        var completed = await repository.GetCompletedLessonsCountForLanguageAsync(userId, language, ct);
        return Summary(language, today, preferences.DailyGoalPoints, stats, days, completed);
    }

    private static RewardsSummaryDto Summary(LanguageCode language, DateOnly today, int goal, UserLanguageStats? stats,
        IReadOnlyDictionary<DateOnly, ProgressDay> days, int completed)
    {
        var streak = stats is null ? 0 : StreakCalculator.ComputeEffectiveStreak(
            stats.LastActivityLocalDate, stats.CurrentStreak, stats.StreakFreezes, today);
        var weekStart = today.AddDays(1 - ContentLimits.DefaultDashboardPeriodDays);
        var activeDays = days.Values.Count(d => d.Active && d.Date >= weekStart);
        days.TryGetValue(today, out var current);

        return new RewardsSummaryDto(language.Value, stats?.TotalXp ?? 0, streak, stats?.LongestStreak ?? 0,
            stats?.StreakFreezes ?? 0, ContentLimits.MaxStreakFreezes, activeDays, ContentLimits.WeeklyDaysForFreezeReward,
            current?.Xp.Total ?? 0, goal, current?.Xp.GoalMet(goal) ?? false, completed,
            (stats?.TotalStudySeconds ?? 0) / SecondsPerMinute);
    }
}
