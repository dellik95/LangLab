using System.Security.Cryptography;
using System.Text;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Admin;

public sealed class AdminAiAnalyticsHandler(
    IAdminAiRepository repository,
    IClock clock)
{
    private const decimal UsdToEurRate = 0.92m;

    public async Task<AdminAiUsageSummaryDto> GetUsageSummaryAsync(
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

    public async Task<AdminAiExecutionLogsPageDto> QueryLogsAsync(
        string? period,
        string? agentKey,
        string? targetLanguage,
        string? status,
        string? traceId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);
        DateTimeOffset? fromUtc = string.IsNullOrWhiteSpace(period) || string.Equals(period, "all", StringComparison.OrdinalIgnoreCase)
            ? null
            : clock.UtcNow.AddDays(-ParsePeriod(period).Days);

        AiExecutionStatus? parsedStatus = Enum.TryParse<AiExecutionStatus>(status, ignoreCase: true, out var s) ? s : null;

        var (items, totalCount) = await repository.QueryExecutionLogsAsync(
            fromUtc,
            NormalizeOptional(agentKey),
            NormalizeOptional(targetLanguage),
            parsedStatus,
            string.IsNullOrWhiteSpace(traceId) ? null : traceId.Trim(),
            safePage,
            safePageSize,
            cancellationToken);

        return new AdminAiExecutionLogsPageDto(
            Items: items.Select(l => new AdminAiExecutionLogDto(
                l.Id,
                AnonymizeUserId(l.UserId),
                l.AgentKey,
                l.Provider,
                l.Model,
                l.PromptVersion,
                l.TargetLanguage,
                l.InstructionLocale,
                l.LevelCode,
                l.InputTokens,
                l.OutputTokens,
                l.CostUsd,
                ToEur(l.CostUsd),
                l.DurationMs,
                l.Status.ToString(),
                l.ErrorCode,
                l.TraceId,
                l.CreatedAtUtc)).ToArray(),
            TotalCount: totalCount,
            Page: safePage,
            PageSize: safePageSize);
    }

    public async Task<AdminAiSafetyReportsPageDto> QuerySafetyReportsAsync(
        string? status,
        string? agentKey,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);
        AiSafetyReportStatus? parsedStatus = Enum.TryParse<AiSafetyReportStatus>(status, ignoreCase: true, out var s) ? s : null;

        var (items, totalCount) = await repository.QuerySafetyReportsAsync(
            parsedStatus,
            NormalizeOptional(agentKey),
            safePage,
            safePageSize,
            cancellationToken);

        return new AdminAiSafetyReportsPageDto(
            Items: items.Select(MapSafetyReport).ToArray(),
            TotalCount: totalCount,
            Page: safePage,
            PageSize: safePageSize);
    }

    public async Task<Outcome<AdminAiSafetyReportDto>> UpdateSafetyReportStatusAsync(
        Guid reportId,
        UpdateAiSafetyReportStatusRequest request,
        Guid adminUserId,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<AiSafetyReportStatus>(request.Status, ignoreCase: true, out var parsedStatus))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "status",
                "Status must be one of: Open, Reviewed, Resolved, Dismissed."));
        }

        var report = await repository.FindSafetyReportByIdAsync(reportId, cancellationToken);
        if (report is null)
        {
            return new DomainFailure(new NotFoundFailure(
                AiErrorCodes.SafetyReportNotFound,
                $"AI safety report '{reportId}' was not found."));
        }

        report.UpdateStatus(parsedStatus, request.ResolutionNote, adminUserId, clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);

        return MapSafetyReport(report);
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

    private static AdminAiSafetyReportDto MapSafetyReport(AiSafetyReport r) => new(
        r.Id,
        AnonymizeUserId(r.UserId),
        r.AgentKey,
        r.TraceId,
        r.Reason,
        r.Snippet,
        r.Status.ToString(),
        r.ResolutionNote,
        r.ReviewedBy,
        r.ReviewedAtUtc,
        r.CreatedAtUtc);

    private static (string Period, int Days) ParsePeriod(string? period) =>
        period?.Trim().ToLowerInvariant() switch
        {
            "7d" => ("7d", 7),
            "90d" => ("90d", 90),
            _ => ("30d", 30)
        };

    private static string? NormalizeOptional(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || string.Equals(value.Trim(), "all", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        return value.Trim().ToLowerInvariant();
    }

    private static decimal ToEur(decimal usd) => Math.Round(usd * UsdToEurRate, 6, MidpointRounding.AwayFromZero);

    private static string AnonymizeUserId(Guid userId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(userId.ToString("N")));
        return $"usr_{Convert.ToHexString(hash)[..8].ToLowerInvariant()}";
    }
}
