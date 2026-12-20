using LangLab.BuildingBlocks.Infrastructure.Recovery;
using static LangLab.BuildingBlocks.Infrastructure.Recovery.RecoveryResult;
using LangLab.Ai.Domain.Enums;
using LangLab.Ai.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Recovery;

public sealed class QuotaRecovery(AiDbContext db, TimeProvider time)
{
    public async Task<RecoveryResult> RunAsync(Guid id,
        Func<object, RecoveryResult?> preview, CancellationToken ct)
    {
        var quota = await db.AiQuotas.SingleOrDefaultAsync(q => q.Id == id, ct);
        if (quota is null) return Review("Quota not found.");
        var outstanding = db.UsageReservations.AsNoTracking().Where(r => r.UserId == quota.UserId &&
            r.AgentKey == quota.AgentKey && r.Bucket == quota.PeriodKey && r.State == ReservationState.Reserved);
        if (await outstanding.AnyAsync(r => r.RequestHash == null || r.RequestHash == "" ||
            r.ReservedTokens < 0 || r.ReservedUsd < 0, ct))
            return Review("Incomplete reservation or unknown price. Verify the provider ledger.");
        var tokens = await outstanding.SumAsync(r => (long)r.ReservedTokens, ct);
        var dollars = await outstanding.SumAsync(r => r.ReservedUsd, ct);
        if (quota.SpentUsd + dollars > quota.MonthlySpendCapUsd || (long)quota.UsedTokens + tokens > quota.MonthlyTokenLimit)
            return Review("Outstanding reservations exceed the quota or storage limit.");
        var evidence = new { quota.RowVersion, quota.ReservedTokens, quota.ReservedUsd, Tokens = tokens, Dollars = dollars };
        if (tokens == quota.ReservedTokens && dollars == quota.ReservedUsd)
            return new(RecoveryStatus.NoChange, evidence);
        if (preview(evidence) is { } pending) return pending;
        // Every live reservation updates the quota rowversion in its own transaction.
        quota.ReconcileOutstanding((int)tokens, dollars, time.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return new(RecoveryStatus.Applied, evidence);
    }
}
