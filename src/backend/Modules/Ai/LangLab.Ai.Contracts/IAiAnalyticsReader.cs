
namespace LangLab.Ai.Contracts;

public sealed record AiAgentUsageSummaryDto(
    string AgentKey,
    int Requests,
    long TotalTokens,
    decimal EstimatedCostUsd,
    double AverageLatencyMs);

public sealed record AiAnalytics(int Requests, int PreviousRequests, decimal Cost, IReadOnlyList<AiAgentUsageSummaryDto> ByAgent);

public interface IAiAnalyticsReader
{
    Task<AiAnalytics> ReadAsync(DateTimeOffset currentStartOffset, DateTimeOffset prevStartOffset, string? langFilter, CancellationToken cancellationToken);
}
