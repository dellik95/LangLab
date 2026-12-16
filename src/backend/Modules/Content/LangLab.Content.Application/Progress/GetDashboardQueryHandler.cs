using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Progress.RewardProjections;
using static LangLab.Content.Application.Progress.StudentRewards;

namespace LangLab.Content.Application.Progress;

public sealed class GetDashboardQueryHandler(
    IStudentProgressRepository repository,
    StudentRewards studentRewards)
{
    private const int RecentDashboardActivityLimit = 5;

    public async Task<DashboardDto> HandleAsync(
        Guid userId,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = studentRewards._timeProvider.GetUtcNow();
        var timezone = NormalizeTimezone(preferences.Timezone);
        var todayLocalDate = StreakCalculator.ToLocalDate(nowUtc, timezone);
        var targetLanguage = LanguageCode.FromTrusted(NormalizeLanguage(preferences.ActiveTargetLanguage));
        var dailyGoalMinutes = NormalizeDailyGoal(preferences.DailyMinutes);

        var rewards = await studentRewards.BuildRewardsSummaryAsync(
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
}
