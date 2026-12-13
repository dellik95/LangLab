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
