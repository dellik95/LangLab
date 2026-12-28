using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using static LangLab.Ai.Application.Features.Admin.AdminAiAnalyticsRules;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class QueryLogsQueryHandler(
    IAdminAiRepository repository,
    IClock clock)
{
    public async Task<AdminAiExecutionLogsPageDto> HandleAsync(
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
}
