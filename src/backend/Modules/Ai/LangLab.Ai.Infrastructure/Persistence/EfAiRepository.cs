using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class EfAiRepository(AiDbContext dbContext) : IAiRepository
{
    // Bounded striped semaphore pool prevents unbounded memory growth while serializing per-(user, agent, bucket) quota mutations.
    private static readonly SemaphoreSlim[] QuotaLockPool = Enumerable.Range(0, 256)
        .Select(static _ => new SemaphoreSlim(1, 1))
        .ToArray();

    private static SemaphoreSlim AcquireLockStripe(string lockKey)
    {
        var hash = StringComparer.Ordinal.GetHashCode(lockKey);
        return QuotaLockPool[(hash & int.MaxValue) % QuotaLockPool.Length];
    }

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
        catch (DbUpdateException)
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
        var lockKey = $"{userId:N}:{normalizedKey}:{periodKey}";
        var gate = AcquireLockStripe(lockKey);

        await gate.WaitAsync(cancellationToken);
        try
        {
            var existingReservation = await dbContext.UsageReservations
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    r => r.UserId == userId && r.RequestId == requestId,
                    cancellationToken);

            if (existingReservation is not null)
            {
                if (existingReservation.State == ReservationState.Committed)
                {
                    return new BudgetReservationResult(
                        BudgetReservationStatus.IdempotentReplay,
                        existingReservation,
                        existingReservation.ResultJson);
                }

                if (existingReservation.State == ReservationState.Reserved)
                {
                    return new BudgetReservationResult(
                        BudgetReservationStatus.InProgressDuplicate,
                        existingReservation,
                        null);
                }
            }

            const int maxAttempts = 3;
            for (var attempt = 0; attempt < maxAttempts; attempt++)
            {
                var quota = await GetOrCreateQuotaAsync(
                    userId,
                    normalizedKey,
                    periodKey,
                    defaultTokenLimit,
                    defaultSpendCapUsd,
                    nowUtc,
                    cancellationToken);

                if (quota.IsSpendCapReached(estimatedCostUsd))
                {
                    return new BudgetReservationResult(
                        BudgetReservationStatus.SpendCapExceeded,
                        null,
                        null,
                        RetryAfterSeconds: 3600);
                }

                if (!quota.CanReserve(estimatedTokens, estimatedCostUsd))
                {
                    return new BudgetReservationResult(
                        BudgetReservationStatus.TokenQuotaExceeded,
                        null,
                        null,
                        RetryAfterSeconds: 60);
                }

                quota.Reserve(estimatedTokens, nowUtc);
                var reservation = UsageReservation.Create(
                    userId,
                    requestId,
                    normalizedKey,
                    periodKey,
                    estimatedTokens,
                    traceId,
                    nowUtc);

                dbContext.UsageReservations.Add(reservation);

                try
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                    return new BudgetReservationResult(BudgetReservationStatus.Reserved, reservation, null);
                }
                catch (DbUpdateConcurrencyException)
                {
                    dbContext.Entry(reservation).State = EntityState.Detached;
                    await dbContext.Entry(quota).ReloadAsync(cancellationToken);
                }
                catch (DbUpdateException)
                {
                    dbContext.Entry(reservation).State = EntityState.Detached;
                    await dbContext.Entry(quota).ReloadAsync(cancellationToken);
                    var replay = await dbContext.UsageReservations
                        .AsNoTracking()
                        .FirstOrDefaultAsync(r => r.UserId == userId && r.RequestId == requestId, cancellationToken);
                    if (replay is not null && replay.State == ReservationState.Committed)
                    {
                        return new BudgetReservationResult(BudgetReservationStatus.IdempotentReplay, replay, replay.ResultJson);
                    }
                    throw;
                }
            }

            return new BudgetReservationResult(BudgetReservationStatus.TokenQuotaExceeded, null, null, RetryAfterSeconds: 60);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task CommitReservationAsync(
        Guid reservationId,
        int actualTokens,
        decimal actualCostUsd,
        string serializedResultJson,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var reservation = await dbContext.UsageReservations.FirstOrDefaultAsync(r => r.Id == reservationId, cancellationToken);
        if (reservation is null)
        {
            return;
        }

        var lockKey = $"{reservation.UserId:N}:{reservation.AgentKey}:{reservation.Bucket}";
        var gate = AcquireLockStripe(lockKey);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var quota = await dbContext.AiQuotas.FirstOrDefaultAsync(
                q => q.UserId == reservation.UserId && q.AgentKey == reservation.AgentKey && q.PeriodKey == reservation.Bucket,
                cancellationToken);

            quota?.Commit(reservation.ReservedTokens, actualTokens, actualCostUsd, nowUtc);
            reservation.MarkCommitted(serializedResultJson, nowUtc);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task ReleaseReservationAsync(
        Guid reservationId,
        ReservationState terminalState,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var reservation = await dbContext.UsageReservations.FirstOrDefaultAsync(r => r.Id == reservationId, cancellationToken);
        if (reservation is null)
        {
            return;
        }

        var lockKey = $"{reservation.UserId:N}:{reservation.AgentKey}:{reservation.Bucket}";
        var gate = AcquireLockStripe(lockKey);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var quota = await dbContext.AiQuotas.FirstOrDefaultAsync(
                q => q.UserId == reservation.UserId && q.AgentKey == reservation.AgentKey && q.PeriodKey == reservation.Bucket,
                cancellationToken);

            quota?.Release(reservation.ReservedTokens, nowUtc);
            if (terminalState == ReservationState.Failed)
            {
                reservation.MarkFailed(nowUtc);
            }
            else
            {
                reservation.MarkReleased(nowUtc);
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task AddExecutionLogAsync(AiExecutionLog log, CancellationToken cancellationToken = default)
    {
        dbContext.AiExecutionLogs.Add(log);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<TranslationEntry?> GetTranslationByRequestIdAsync(
        Guid userId,
        string requestId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.TranslationEntries
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserId == userId && e.RequestId == requestId, cancellationToken);
    }

    public async Task AddTranslationEntryAsync(TranslationEntry entry, CancellationToken cancellationToken = default)
    {
        dbContext.TranslationEntries.Add(entry);
        await dbContext.SaveChangesAsync(cancellationToken);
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
