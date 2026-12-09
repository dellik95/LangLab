using LangLab.Ai.Contracts;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class AiAnalyticsReader(AiDbContext aiDb) : IAiAnalyticsReader
{
    public async Task<AiAnalytics> ReadAsync(DateTimeOffset currentStartOffset, DateTimeOffset prevStartOffset, string? langFilter, CancellationToken cancellationToken)
    {
        var aiBase = aiDb.AiExecutionLogs.AsNoTracking().AsQueryable();
        if (langFilter is not null)
        {
            aiBase = aiBase.Where(l => l.TargetLanguage == langFilter);
        }

        var groups = await aiBase.Where(l => l.CreatedAtUtc >= currentStartOffset)
            .GroupBy(l => l.AgentKey)
            .Select(g => new {
                Agent = g.Key, Requests = g.Count(), Tokens = g.Sum(l => (long)l.InputTokens + l.OutputTokens),
                Cost = g.Sum(l => l.CostUsd), Latency = g.Average(l => (double)l.DurationMs)
            })
            .OrderByDescending(g => g.Requests).ThenBy(g => g.Agent).ToListAsync(cancellationToken);
        var previous = await aiBase.CountAsync(l => l.CreatedAtUtc >= prevStartOffset && l.CreatedAtUtc < currentStartOffset, cancellationToken);
        var agents = groups.Select(g => new AiAgentUsageSummaryDto(g.Agent, g.Requests, g.Tokens,
            Math.Round(g.Cost, 4), Math.Round(g.Latency, 1))).ToArray();
        return new(groups.Sum(g => g.Requests), previous, Math.Round(groups.Sum(g => g.Cost), 4), agents);
    }
}
