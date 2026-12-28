using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Progress;

public sealed class GetDashboardQueryHandler(StudentProgressReader reader)
{
    private const int RecentDashboardActivityLimit = 5;

    public async Task<DashboardDto> HandleAsync(
        Guid userId, StudentLearningPreferences preferences, CancellationToken cancellationToken = default)
    {
        var report = await reader.ReadReportAsync(userId, preferences, ContentLimits.DefaultDashboardPeriodDays,
            RecentDashboardActivityLimit, includeContent: false, cancellationToken);
        return new DashboardDto(report.Rewards.TargetLanguage, report.Rewards, report.NextLesson,
            report.Activity, report.Courses, report.Recent);
    }
}
