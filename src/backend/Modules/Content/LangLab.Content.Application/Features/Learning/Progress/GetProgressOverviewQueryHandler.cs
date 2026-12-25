using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Learning.Progress.RewardProjections;

namespace LangLab.Content.Application.Features.Learning.Progress;

public sealed class GetProgressOverviewQueryHandler(StudentProgressReader reader)
{
    private const int RecentProgressActivityLimit = 10;

    public async Task<StudentProgressOverviewDto> HandleAsync(
        Guid userId, int? requestedPeriodDays, StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var period = Math.Clamp(requestedPeriodDays ?? ContentLimits.DefaultDashboardPeriodDays,
            1, ContentLimits.MaxProgressPeriodDays);
        var report = await reader.ReadReportAsync(userId, preferences, period,
            RecentProgressActivityLimit, includeContent: true, cancellationToken);
        var total = report.Lessons.Count;

        return new StudentProgressOverviewDto(report.Rewards.TargetLanguage, period, report.Rewards,
            ComputePercent(report.Rewards.CompletedLessonsCount, total), total,
            report.Activity.Sum(d => d.LessonsCompleted), report.StudyMinutes, report.Activity.Sum(d => d.XpEarned),
            report.Activity, SkillProgress.Calculate(report.Lessons), report.Courses, report.Recent, report.NextLesson);
    }
}
