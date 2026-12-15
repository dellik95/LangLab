using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class EfAiRepository(AiDbContext dbContext) : IAiRepository
{
    private const int MaxAttempts = 6;

    public async Task<AgentVersion?> GetActiveAgentVersionAsync(
        string agentKey,
        CancellationToken cancellationToken = default)
    {
        var normalized = agentKey.Trim().ToLowerInvariant();
        return await dbContext.AgentVersions
            .AsNoTracking()
            .Where(a => a.AgentKey == normalized && a.IsActive)
            .OrderByDescending(a => a.Version)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AiQuota> GetOrCreateQuotaAsync(
        Guid userId,
        string agentKey,
        string periodKey,
        int defaultTokenLimit,
        decimal defaultSpendCapUsd,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = agentKey.Trim().ToLowerInvariant();
        var existing = await dbContext.AiQuotas
            .FirstOrDefaultAsync(
                q => q.UserId == userId && q.AgentKey == normalizedKey && q.PeriodKey == periodKey,
                cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        var created = AiQuota.Create(userId, normalizedKey, periodKey, defaultTokenLimit, defaultSpendCapUsd, nowUtc);
        dbContext.AiQuotas.Add(created);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return created;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            dbContext.Entry(created).State = EntityState.Detached;
            return await dbContext.AiQuotas
                .FirstAsync(
                    q => q.UserId == userId && q.AgentKey == normalizedKey && q.PeriodKey == periodKey,
                    cancellationToken);
        }
    }

    public async Task<BudgetReservationResult> TryReserveBudgetAsync(
        Guid userId,
        string requestId,
        string requestHash,
        string agentKey,
        string periodKey,
        int estimatedTokens,
        decimal estimatedCostUsd,
        int defaultTokenLimit,
        decimal defaultSpendCapUsd,
        string traceId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = agentKey.Trim().ToLowerInvariant();
        requestId = requestId.Trim();
        estimatedCostUsd = decimal.Ceiling(estimatedCostUsd * AiLimits.MicroDollarsPerDollar) / AiLimits.MicroDollarsPerDollar;
        await ReleaseExpiredAsync(nowUtc, userId, AiLimits.ReservationCleanupBatch, cancellationToken);

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var existing = await dbContext.UsageReservations.AsNoTracking()
                .SingleOrDefaultAsync(r => r.UserId == userId && r.RequestId == requestId, cancellationToken);
            if (existing is not null)
            {
                if (existing.AgentKey != normalizedKey || existing.RequestHash != requestHash)
                    return new(BudgetReservationStatus.RequestConflict, null, null);

                return existing.State switch
                {
                    ReservationState.Committed => new(BudgetReservationStatus.IdempotentReplay, existing, existing.ResultJson),
                    ReservationState.Reserved => new(BudgetReservationStatus.InProgressDuplicate, existing, null),
                    _ => new(BudgetReservationStatus.TerminalFailure, existing, null)
                };
            }

            var quota = await GetOrCreateQuotaAsync(userId, normalizedKey, periodKey, defaultTokenLimit,
                defaultSpendCapUsd, nowUtc, cancellationToken);
            if (quota.IsSpendCapReached(estimatedCostUsd))
                return new(BudgetReservationStatus.SpendCapExceeded, null, null, RetryAfterSeconds: AiLimits.SpendCapRetrySeconds);
            if (!quota.CanReserve(estimatedTokens, estimatedCostUsd))
                return new(BudgetReservationStatus.TokenQuotaExceeded, null, null, RetryAfterSeconds: AiLimits.TokenLimitRetrySeconds);

            quota.Reserve(estimatedTokens, estimatedCostUsd, nowUtc);
            var reservation = UsageReservation.Create(userId, requestId, normalizedKey, periodKey,
                estimatedTokens, estimatedCostUsd, requestHash, traceId, nowUtc);
            dbContext.UsageReservations.Add(reservation);
            if (await TrySaveBudgetAsync(quota, reservation, cancellationToken))
                return new(BudgetReservationStatus.Reserved, reservation, null);
        }

        return new(BudgetReservationStatus.ConcurrentUpdate, null, null);
    }

    public Task<UsageReservation?> ReadReservationAsync(Guid id, CancellationToken ct) =>
        dbContext.UsageReservations.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);

    public Task<bool> CommitReservationAsync(
        Guid reservationId, int actualTokens, decimal actualCostUsd, string serializedResultJson,
        DateTimeOffset nowUtc, CancellationToken cancellationToken = default) =>
        FinishAsync(reservationId, ReservationState.Committed, nowUtc, actualTokens, actualCostUsd,
            serializedResultJson, cancellationToken);

    public async Task ReleaseReservationAsync(
        Guid reservationId, ReservationState terminalState, DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        if (terminalState is not (ReservationState.Failed or ReservationState.Released))
            throw new ArgumentOutOfRangeException(nameof(terminalState));

        await FinishAsync(reservationId, terminalState, nowUtc, 0, 0m, null, cancellationToken);
    }

    internal async Task ReleaseExpiredAsync(DateTimeOffset now, Guid? userId, int limit, CancellationToken ct)
    {
        var cutoff = now - AiLimits.ReservationLifetime;
        var expired = await dbContext.UsageReservations.AsNoTracking()
            .Where(r => r.State == ReservationState.Reserved && r.UpdatedAtUtc < cutoff &&
                (userId == null || r.UserId == userId))
            .OrderBy(r => r.UpdatedAtUtc).Select(r => r.Id).Take(limit).ToArrayAsync(ct);
        foreach (var id in expired)
            await ReleaseReservationAsync(id, ReservationState.Failed, now, ct);
    }

    private async Task<bool> FinishAsync(Guid id, ReservationState target, DateTimeOffset now,
        int tokens, decimal cost, string? json, CancellationToken ct)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            // Read the balance before the state. If another finalizer wins between the
            // reads, its terminal state prevents subtracting from the newer balance twice.
            var quota = await (from r in dbContext.UsageReservations
                               join q in dbContext.AiQuotas
                                   on new { r.UserId, r.AgentKey, Period = r.Bucket }
                                   equals new { q.UserId, q.AgentKey, Period = q.PeriodKey }
                               where r.Id == id
                               select q).SingleOrDefaultAsync(ct);
            if (quota is null) return false;
            var reservation = await dbContext.UsageReservations.SingleOrDefaultAsync(r => r.Id == id, ct);
            if (reservation is null) return false;
            await dbContext.Entry(reservation).ReloadAsync(ct);
            if (dbContext.Entry(reservation).State == EntityState.Detached) return false;
            if (reservation.State != ReservationState.Reserved) return reservation.State == target;

            if (target == ReservationState.Committed)
            {
                quota.Commit(reservation.ReservedTokens, reservation.ReservedUsd, tokens, cost, now);
                reservation.MarkCommitted(json!, now);
            }
            else
            {
                quota.Release(reservation.ReservedTokens, reservation.ReservedUsd, now);
                if (target == ReservationState.Failed) reservation.MarkFailed(now);
                else reservation.MarkReleased(now);
            }

            if (await TrySaveBudgetAsync(quota, reservation, ct)) return true;
        }

        throw new DbUpdateConcurrencyException("Could not finalize the AI reservation after bounded retries.");
    }

    private async Task<bool> TrySaveBudgetAsync(AiQuota quota, UsageReservation reservation, CancellationToken ct)
    {
        try
        {
            await dbContext.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException ||
            ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            dbContext.Entry(quota).State = EntityState.Detached;
            dbContext.Entry(reservation).State = EntityState.Detached;
            return false;
        }
        catch
        {
            dbContext.Entry(quota).State = EntityState.Detached;
            dbContext.Entry(reservation).State = EntityState.Detached;
            throw;
        }
    }

    public async Task AddExecutionLogAsync(AiExecutionLog log, CancellationToken cancellationToken = default)
    {
        dbContext.AiExecutionLogs.Add(log);
        try { await dbContext.SaveChangesAsync(cancellationToken); }
        catch
        {
            dbContext.Entry(log).State = EntityState.Detached;
            throw;
        }
    }

    public async Task<IReadOnlyList<TranslationEntry>> GetUserTranslationsAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.TranslationEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> DeleteUserTranslationAsync(
        Guid userId,
        Guid entryId,
        CancellationToken cancellationToken = default)
    {
        var entry = await dbContext.TranslationEntries
            .FirstOrDefaultAsync(e => e.Id == entryId && e.UserId == userId, cancellationToken);
        if (entry is null)
        {
            return false;
        }

        dbContext.TranslationEntries.Remove(entry);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task AddSafetyReportAsync(AiSafetyReport report, CancellationToken cancellationToken = default)
    {
        dbContext.AiSafetyReports.Add(report);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AiSafetyReport>> GetRecentSafetyReportsAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.AiSafetyReports
            .AsNoTracking()
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }
}
