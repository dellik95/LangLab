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

        var currentAiLogs = await aiBase
            .Where(l => l.CreatedAtUtc >= currentStartOffset)
            .Select(l => new { l.AgentKey, l.InputTokens, l.OutputTokens, l.CostUsd, l.DurationMs })
            .ToListAsync(cancellationToken);

        var prevAiCount = await aiBase
            .CountAsync(l => l.CreatedAtUtc >= prevStartOffset && l.CreatedAtUtc < currentStartOffset, cancellationToken);

        var totalAiCost = Math.Round(currentAiLogs.Sum(l => l.CostUsd), 4);

        var aiByAgent = currentAiLogs
            .GroupBy(l => l.AgentKey)
            .Select(g => new AiAgentUsageSummaryDto(
                g.Key,
                g.Count(),
                g.Sum(x => (long)x.InputTokens + x.OutputTokens),
                Math.Round(g.Sum(x => x.CostUsd), 4),
                Math.Round(g.Average(x => x.DurationMs), 1)))
            .OrderByDescending(x => x.Requests)
            .ToArray();

        return new(currentAiLogs.Count, prevAiCount, totalAiCost, aiByAgent);
    }
}
