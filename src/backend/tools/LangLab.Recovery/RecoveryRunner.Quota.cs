using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.Ai.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Recovery;

public sealed partial class RecoveryRunner
{
    private async Task<RecoveryResult> QuotaAsync(RecoveryTarget target, string? confirmation, CancellationToken ct)
    {
        await using var db = new AiDbContext(Options<AiDbContext>(AiSchema.Name, AiSchema.MigrationsHistoryTable));
        var quota = await db.AiQuotas.SingleOrDefaultAsync(q => q.Id == target.Id, ct);
        if (quota is null) return Review("Quota not found.");
        var outstanding = db.UsageReservations.AsNoTracking().Where(r => r.UserId == quota.UserId &&
            r.AgentKey == quota.AgentKey && r.Bucket == quota.PeriodKey && r.State == ReservationState.Reserved);
        if (await outstanding.AnyAsync(r => r.RequestHash == null || r.RequestHash == "" ||
            r.ReservedTokens < 0 || r.ReservedUsd < 0, ct))
            return Review("Legacy reservation or unknown price. Verify the provider ledger.");
        var tokens = await outstanding.SumAsync(r => (long)r.ReservedTokens, ct);
        var dollars = await outstanding.SumAsync(r => r.ReservedUsd, ct);
        if (quota.SpentUsd + dollars > quota.MonthlySpendCapUsd || (long)quota.UsedTokens + tokens > quota.MonthlyTokenLimit)
            return Review("Outstanding reservations exceed the quota or storage limit.");
        var evidence = new { quota.RowVersion, quota.ReservedTokens, quota.ReservedUsd, Tokens = tokens, Dollars = dollars };
        if (tokens == quota.ReservedTokens && dollars == quota.ReservedUsd)
            return new(RecoveryStatus.NoChange, evidence);
        if (Preview(target, evidence, confirmation) is { } preview) return preview;
        // Every live reservation updates the quota rowversion in its own transaction.
        quota.ReconcileOutstanding((int)tokens, dollars, time.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return new(RecoveryStatus.Applied, evidence);
    }
}
