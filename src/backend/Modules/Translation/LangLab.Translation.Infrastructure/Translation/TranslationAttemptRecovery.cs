using LangLab.Translation.Application.Features.Translation;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Domain.Entities;
using LangLab.Translation.Infrastructure.Options;
using LangLab.Translation.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Translation.Infrastructure.Translation;

/// <summary>
/// Reconciles in-flight cloud translation attempts abandoned by a process crash (TR06).
/// Attempts never dispatched are marked Rejected (releasing quota); dispatched attempts become
/// Unknown with conservative snapshot pricing so spend protection never fabricates zero cost.
/// </summary>
public sealed class TranslationAttemptRecovery(
    TranslationDbContext db,
    IClock clock,
    IOptions<TranslationOptions> options,
    ILogger<TranslationAttemptRecovery> logger)
{
    private const int BatchSize = 50;

    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var cutoff = now.AddSeconds(-options.Value.AttemptRecoveryCutoffSeconds);
        var stale = await db.Set<TranslationAttempt>()
            .Where(x => (x.Status == TranslationAttemptStatus.Pending ||
                         x.Status == TranslationAttemptStatus.Reserved ||
                         x.Status == TranslationAttemptStatus.Dispatched) &&
                        x.StartedAtUtc < cutoff)
            .OrderBy(x => x.StartedAtUtc)
            .ThenBy(x => x.Id)
            .Take(BatchSize)
            .ToListAsync(ct);

        if (stale.Count == 0) return 0;

        foreach (var attempt in stale)
        {
            var elapsed = (int)Math.Clamp((now - attempt.StartedAtUtc).TotalMilliseconds, 0, int.MaxValue);
            if (attempt.DispatchedAtUtc is null)
            {
                attempt.Reject(TranslationAttemptStatus.Rejected, elapsed, now);
            }
            else
            {
                attempt.MarkUnknown(elapsed, now);
                TranslationMetrics.RecordUncertainCost(attempt.Provider, attempt.Operation);
            }
            TranslationMetrics.RecordAttempt(attempt.Provider, attempt.Operation, attempt.Status, attempt.CostUsd, attempt.DurationMs);
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Recovered {Count} stale translation attempts", stale.Count);
        return stale.Count;
    }
}
