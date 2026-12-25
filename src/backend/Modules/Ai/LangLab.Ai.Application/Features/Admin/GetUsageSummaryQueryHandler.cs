using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using static LangLab.Ai.Application.Features.Admin.AdminAiAnalyticsRules;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class GetUsageSummaryQueryHandler(
    IAdminAiRepository repository,
    IClock clock)
{
    public async Task<AdminAiUsageSummaryDto> HandleAsync(
        string? period,
        string? agentKey,
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var (normalizedPeriod, days) = ParsePeriod(period);
        var nowUtc = clock.UtcNow;
        var fromUtc = nowUtc.AddDays(-days);
        var cleanAgent = NormalizeOptional(agentKey);
        var cleanLang = NormalizeOptional(targetLanguage);

        var logs = await repository.GetExecutionLogsSinceAsync(fromUtc, cleanAgent, cleanLang, cancellationToken);

        var totalRequests = logs.Count;
        var succeeded = logs.Count(l => l.Status == AiExecutionStatus.Succeeded);
        var errors = totalRequests - succeeded;
        var errorRate = totalRequests == 0 ? 0.0 : Math.Round((errors * 100.0) / totalRequests, 2);
        var totalInputTokens = logs.Sum(l => (long)l.InputTokens);
        var totalOutputTokens = logs.Sum(l => (long)l.OutputTokens);
        var totalCostUsd = Math.Round(logs.Sum(l => l.CostUsd), 6, MidpointRounding.AwayFromZero);
        var totalCostEur = ToEur(totalCostUsd);

        var durations = logs.Select(l => l.DurationMs).OrderBy(d => d).ToArray();
        var avgDurationMs = durations.Length == 0 ? 0 : (int)Math.Round(durations.Average());
        var p95DurationMs = durations.Length == 0
            ? 0
            : durations[Math.Clamp((int)Math.Ceiling(durations.Length * 0.95) - 1, 0, durations.Length - 1)];

        var byAgent = BuildBreakdown(logs, l => l.AgentKey);
        var byLanguage = BuildBreakdown(logs, l => l.TargetLanguage);
        var byModel = BuildBreakdown(logs, l => l.Model);

        var dailyMap = logs
            .GroupBy(l => l.CreatedAtUtc.UtcDateTime.ToString("yyyy-MM-dd"))
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        var dailySeries = new List<AdminAiDailyUsageDto>(days);
        var startDay = nowUtc.UtcDateTime.Date.AddDays(-(days - 1));
        for (var i = 0; i < days; i++)
        {
            var dateStr = startDay.AddDays(i).ToString("yyyy-MM-dd");
            if (dailyMap.TryGetValue(dateStr, out var dayLogs))
            {
                var dayCostUsd = Math.Round(dayLogs.Sum(l => l.CostUsd), 6, MidpointRounding.AwayFromZero);
                dailySeries.Add(new AdminAiDailyUsageDto(
                    dateStr,
                    dayLogs.Count,
                    dayLogs.Count(l => l.Status != AiExecutionStatus.Succeeded),
                    dayLogs.Sum(l => (long)l.InputTokens + l.OutputTokens),
                    dayCostUsd,
                    ToEur(dayCostUsd)));
            }
            else
            {
                dailySeries.Add(new AdminAiDailyUsageDto(dateStr, 0, 0, 0, 0m, 0m));
            }
        }

        return new AdminAiUsageSummaryDto(
            Period: normalizedPeriod,
            AgentKey: cleanAgent,
            TargetLanguage: cleanLang,
            TotalRequests: totalRequests,
            SucceededRequests: succeeded,
            ErrorRequests: errors,
            ErrorRatePercent: errorRate,
            TotalInputTokens: totalInputTokens,
            TotalOutputTokens: totalOutputTokens,
            TotalCostUsd: totalCostUsd,
            TotalCostEur: totalCostEur,
            AvgDurationMs: avgDurationMs,
            P95DurationMs: p95DurationMs,
            ByAgent: byAgent,
            ByLanguage: byLanguage,
            ByModel: byModel,
            DailySeries: dailySeries);
    }

    private static IReadOnlyList<AdminAiBreakdownItemDto> BuildBreakdown(
        IReadOnlyList<AiExecutionLog> logs,
        Func<AiExecutionLog, string> keySelector) =>
        logs.GroupBy(keySelector, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Select(g =>
            {
                var costUsd = Math.Round(g.Sum(l => l.CostUsd), 6, MidpointRounding.AwayFromZero);
                return new AdminAiBreakdownItemDto(
                    Key: g.Key,
                    Requests: g.Count(),
                    Errors: g.Count(l => l.Status != AiExecutionStatus.Succeeded),
                    InputTokens: g.Sum(l => (long)l.InputTokens),
                    OutputTokens: g.Sum(l => (long)l.OutputTokens),
                    CostUsd: costUsd,
                    CostEur: ToEur(costUsd),
                    AvgDurationMs: (int)Math.Round(g.Average(l => l.DurationMs)));
            })
            .ToArray();
}
