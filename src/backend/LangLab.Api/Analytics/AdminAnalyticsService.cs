using LangLab.Ai.Contracts;
using LangLab.Billing.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Contracts;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Analytics;

public sealed record AnalyticsKpiDto(
    string Key,
    double Value,
    double PreviousValue,
    double? DeltaPercent);

public sealed record DailySeriesPointDto(
    string Date,
    int Registrations,
    int ActiveLearners,
    int CompletedLessons,
    int CompletedPractice);

public sealed record AdminAnalyticsOverviewDto(
    string Period,
    int PeriodDays,
    string TargetLanguage,
    int SuppressionThreshold,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<AnalyticsKpiDto> Kpis,
    IReadOnlyList<DailySeriesPointDto> DailySeries,
    IReadOnlyList<CefrCohortDto> CefrDistribution,
    IReadOnlyList<TopCourseAnalyticsDto> TopCourses,
    IReadOnlyList<AiAgentUsageSummaryDto> AiByAgent);

/// <summary>
/// Cross-module read-only analytics aggregator (#44 [O01]) placed in LangLab.Api
/// (composition root) to preserve strict module isolation.
/// Implements GDPR cohort suppression for counts &lt; 5.
/// </summary>
public sealed class AdminAnalyticsService(
    IIdentityAnalyticsReader identity,
    IContentAnalyticsReader content,
    IAiAnalyticsReader ai,
    IBillingAnalyticsReader billing,
    IClock clock)
{
    public const int CohortSuppressionThreshold = 5;

    public async Task<AdminAnalyticsOverviewDto> GetOverviewAsync(
        string? period,
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var days = period?.Trim().ToLowerInvariant() switch
        {
            "7d" => 7,
            "90d" => 90,
            _ => 30
        };
        var normalizedPeriod = $"{days}d";
        LanguageCode? langCodeFilter = null;
        if (!string.IsNullOrWhiteSpace(targetLanguage) && !targetLanguage.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var parsed = LanguageCode.Create(targetLanguage);
            if (parsed.Value is LanguageCode validLang)
            {
                langCodeFilter = validLang;
            }
        }
        var langFilter = langCodeFilter?.Value;

        var nowUtc = clock.UtcNow;
        var currentStart = nowUtc.Date.AddDays(-(days - 1));
        var currentStartOffset = new DateTimeOffset(currentStart, TimeSpan.Zero);
        var prevStartOffset = currentStartOffset.AddDays(-days);

        var users = await identity.ReadAsync(currentStartOffset, prevStartOffset, langCodeFilter, CohortSuppressionThreshold, cancellationToken);
        var learning = await content.ReadAsync(currentStartOffset, prevStartOffset, langCodeFilter, cancellationToken);
        var usage = await ai.ReadAsync(currentStartOffset, prevStartOffset, langFilter, cancellationToken);
        var revenue = await billing.ReadAsync(currentStartOffset, prevStartOffset, cancellationToken);
        var dailyPoints = new List<DailySeriesPointDto>(days);
        for (var i = 0; i < days; i++)
        {
            var date = DateOnly.FromDateTime(currentStart.AddDays(i));
            var day = learning.Days.GetValueOrDefault(date);
            dailyPoints.Add(new(date.ToString("yyyy-MM-dd"), users.Registrations.GetValueOrDefault(date),
                day?.Active ?? 0, day?.Lessons ?? 0, day?.Practice ?? 0));
        }

        var kpis = new AnalyticsKpiDto[]
        {
            new("totalUsers", users.TotalUsers, Math.Max(0, users.TotalUsers - users.NewUsersCurrent), ComputeDelta(users.NewUsersCurrent, users.NewUsersPrev)),
            new("newUsers", users.NewUsersCurrent, users.NewUsersPrev, ComputeDelta(users.NewUsersCurrent, users.NewUsersPrev)),
            new("activeLearners", learning.Active, learning.PreviousActive, ComputeDelta(learning.Active, learning.PreviousActive)),
            new("completedLessons", learning.Lessons, learning.PreviousLessons, ComputeDelta(learning.Lessons, learning.PreviousLessons)),
            new("completedPractice", learning.Practice, learning.PreviousPractice, ComputeDelta(learning.Practice, learning.PreviousPractice)),
            new("aiRequests", usage.Requests, usage.PreviousRequests, ComputeDelta(usage.Requests, usage.PreviousRequests)),
            new("aiCostUsd", (double)usage.Cost, 0, null),
            new("avgPracticeScore", learning.AverageScore, 0, null),
            new("paidSubscriptions", revenue.PaidSubscriptions, 0, null),
            new("billingRevenueEur", Math.Round(revenue.Revenue / 100.0, 2), Math.Round(revenue.PreviousRevenue / 100.0, 2), ComputeDelta(revenue.Revenue, revenue.PreviousRevenue))
        };

        return new AdminAnalyticsOverviewDto(
            normalizedPeriod,
            days,
            langFilter ?? "all",
            CohortSuppressionThreshold,
            nowUtc,
            kpis,
            dailyPoints,
            users.Cohorts,
            learning.Courses,
            usage.ByAgent);
    }

    private static double? ComputeDelta(double current, double previous)
    {
        if (previous <= 0)
        {
            return current > 0 ? 100.0 : 0.0;
        }

        return Math.Round(((current - previous) / previous) * 100.0, 1);
    }
}
