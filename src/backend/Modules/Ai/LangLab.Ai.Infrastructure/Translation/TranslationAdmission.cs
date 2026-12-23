using LangLab.Ai.Application.Translation;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Billing.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Contracts.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Translation;

public sealed record TranslationReservationRequest(
    Guid UserId,
    string Provider,
    int Characters,
    string UnitType = TranslationUnitTypes.Utf16Chars,
    string Operation = "plain",
    string Region = "",
    string CommandRequestId = "",
    int? BatchItemIndex = null,
    bool IsAdminProbe = false);

public sealed class TranslationAdmission(AiDbContext db, IClock clock, IEntitlementChecker entitlements,
    TranslationLimits limits, IOptions<TranslationOptions> options) : ITranslationUsageReader
{
    private const int MaxAttempts = 8;
    private static readonly TimeSpan RateWindow = TimeSpan.FromMinutes(1);

    public Task<Outcome<TranslationAttempt>> ReserveAsync(Guid userId, string provider, int characters, CancellationToken ct) =>
        ReserveAsync(new TranslationReservationRequest(userId, provider, characters), ct);

    public async Task<Outcome<TranslationAttempt>> ReserveAsync(TranslationReservationRequest request, CancellationToken ct)
    {
        var access = await entitlements.GetUserEntitlementsAsync(request.UserId, ct);
        var limit = limits.ForPlan(access.PlanCode);
        DomainFailure unavailable = new UnexpectedFailure(AiErrorCodes.TranslationProviderUnavailable, "Provider is unavailable.");
        if (request.Characters <= 0) return unavailable;

        for (var retry = 0; retry < MaxAttempts; retry++)
        {
            // Concurrency uses TranslationAdmissionState (never TranslationProviderSettings)
            // so ordinary translation traffic cannot cause HTTP 409 conflicts on admin policy forms.
            var states = await db.TranslationAdmissionStates.OrderBy(x => x.Name).ToListAsync(ct);
            var settings = await db.Set<TranslationProviderSettings>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.Name == request.Provider, ct);
            var providerState = states.FirstOrDefault(x => x.Name == request.Provider);
            var now = clock.UtcNow.ToUniversalTime();
            try
            {
                if (settings is not { Enabled: true } || providerState is null) return unavailable;
                var month = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
                if (!request.IsAdminProbe &&
                    (request.Characters > limit || !await HasMonthlyBudgetAsync(request.UserId, limit, request.Characters, month, ct)))
                {
                    TranslationMetrics.RecordPreSendRejection("quota_exceeded", request.Operation);
                    return (DomainFailure)new TooManyRequestsFailure(AiErrorCodes.TranslationQuotaExceeded,
                        "Monthly cloud translation allowance exhausted.", (int)Math.Ceiling((month.AddMonths(1) - now).TotalSeconds));
                }

                var capacity = await EvaluateCapacityAsync(settings, providerState, request.Characters, month, now, ct);
                if (!capacity.Allowed)
                {
                    TranslationMetrics.RecordPreSendRejection(capacity.Reason, request.Operation);
                    return unavailable;
                }

                foreach (var row in states) row.Advance();
                if (capacity.IsHalfOpenProbe) providerState.LastProbeAtUtc = now;

                var attempt = new TranslationAttempt
                {
                    UserId = request.UserId,
                    Provider = request.Provider,
                    Operation = request.Operation,
                    Region = request.Region,
                    CommandRequestId = request.CommandRequestId,
                    BatchItemIndex = request.BatchItemIndex,
                    StartedAtUtc = now,
                    Characters = request.Characters,
                    UnitType = request.UnitType,
                    PricePerMillionSnapshot = settings.PricePerMillion,
                    Currency = "USD",
                    Status = TranslationAttemptStatus.Reserved
                };
                db.Add(attempt);
                try
                {
                    await db.SaveChangesAsync(ct);
                    return attempt;
                }
                catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(e => e.Entity is TranslationAdmissionState))
                {
                    db.Entry(attempt).State = EntityState.Detached;
                }
            }
            finally
            {
                foreach (var row in states) db.Entry(row).State = EntityState.Detached;
            }
        }
        // Never exceed the configured budget if this provider remains busy.
        return unavailable;
    }

    public async Task<long> GetUserMonthlyCharactersAsync(Guid userId, DateTimeOffset monthStartUtc, CancellationToken ct)
    {
        var monthEnd = monthStartUtc.AddMonths(1);
        return await db.Set<TranslationAttempt>().AsNoTracking()
            .Where(x => x.UserId == userId && x.StartedAtUtc >= monthStartUtc && x.StartedAtUtc < monthEnd &&
                x.Status != TranslationAttemptStatus.Rejected)
            .SumAsync(x => (long)x.Characters, ct);
    }

    public async Task<bool> IsCircuitOpenAsync(string provider, DateTimeOffset nowUtc, int circuitFailures, int circuitSeconds, CancellationToken ct)
    {
        if (circuitFailures <= 0) return false;
        var recent = await db.Set<TranslationAttempt>().AsNoTracking()
            .Where(x => x.Provider == provider && x.StartedAtUtc > nowUtc.AddSeconds(-circuitSeconds) &&
                x.Status != TranslationAttemptStatus.Pending && x.Status != TranslationAttemptStatus.Reserved &&
                x.Status != TranslationAttemptStatus.Dispatched && x.Status != TranslationAttemptStatus.Cancelled &&
                x.Status != TranslationAttemptStatus.Rejected)
            .OrderByDescending(x => x.StartedAtUtc).ThenByDescending(x => x.Id)
            .Take(circuitFailures)
            .Select(x => x.Status)
            .ToListAsync(ct);
        return recent.Count >= circuitFailures && recent.All(x => x != TranslationAttemptStatus.Success);
    }

    private async Task<bool> HasMonthlyBudgetAsync(Guid userId, int limit, int characters, DateTimeOffset month, CancellationToken ct)
    {
        var monthEnd = month.AddMonths(1);
        var usage = await db.Set<TranslationAttempt>()
            .Where(x => x.StartedAtUtc >= month && x.StartedAtUtc < monthEnd && x.Status != TranslationAttemptStatus.Rejected)
            .GroupBy(_ => 1).Select(g => new
            {
                Total = g.Sum(x => (long)x.Characters),
                Personal = g.Sum(x => x.UserId == userId ? (long)x.Characters : 0L)
            }).SingleOrDefaultAsync(ct);
        return (usage?.Total ?? 0) + characters <= options.Value.MonthlyCharacterLimit &&
               (usage?.Personal ?? 0) + characters <= limit;
    }

    private async Task<(bool Allowed, bool IsHalfOpenProbe, string Reason)> EvaluateCapacityAsync(
        TranslationProviderSettings settings, TranslationAdmissionState state, int characters,
        DateTimeOffset month, DateTimeOffset now, CancellationToken ct)
    {
        var attempts = db.Set<TranslationAttempt>().Where(x => x.Provider == settings.Name && x.Status != TranslationAttemptStatus.Rejected);
        if (settings.MonthlyCharacterLimit > 0 &&
            await attempts.Where(x => x.StartedAtUtc >= month && x.StartedAtUtc < month.AddMonths(1)).SumAsync(x => (long)x.Characters, ct) + characters > settings.MonthlyCharacterLimit)
            return (false, false, "provider_monthly_limit");
        if (settings.RequestsPerMinute > 0 &&
            await attempts.CountAsync(x => x.StartedAtUtc > now - RateWindow, ct) >= settings.RequestsPerMinute)
            return (false, false, "provider_rpm_limit");
        if (settings.CircuitFailures <= 0) return (true, false, "ok");

        var recent = await attempts
            .Where(x => x.StartedAtUtc > now.AddSeconds(-settings.CircuitSeconds) &&
                x.Status != TranslationAttemptStatus.Pending && x.Status != TranslationAttemptStatus.Reserved &&
                x.Status != TranslationAttemptStatus.Dispatched && x.Status != TranslationAttemptStatus.Cancelled)
            .OrderByDescending(x => x.StartedAtUtc).ThenByDescending(x => x.Id)
            .Take(settings.CircuitFailures)
            .Select(x => new { x.Status, x.StartedAtUtc })
            .ToListAsync(ct);

        if (recent.Count < settings.CircuitFailures || recent.Any(x => x.Status == TranslationAttemptStatus.Success))
            return (true, false, "ok");

        // Half-open single-probe guard: allow one probe across replicas if the failure window has aged past half of CircuitSeconds
        // and no probe was already admitted in the last probe interval.
        var cooldown = TimeSpan.FromSeconds(Math.Max(1, settings.CircuitSeconds));
        var probeReady = state.LastProbeAtUtc is null || (now - state.LastProbeAtUtc.Value) >= cooldown;
        var oldestInWindow = recent[^1].StartedAtUtc;
        if (probeReady && (now - oldestInWindow) >= cooldown)
            return (true, true, "half_open_probe");

        return (false, false, "circuit_open");
    }
}
