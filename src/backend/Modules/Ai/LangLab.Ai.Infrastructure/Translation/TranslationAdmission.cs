using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Billing.Contracts;
using LangLab.Identity.Contracts.Authorization;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Extensions.Options;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Translation;

public sealed class TranslationAdmission(AiDbContext db, IClock clock, IEntitlementChecker entitlements,
    TranslationLimits limits, IOptions<TranslationOptions> options)
{
    private const int MaxAttempts = 8;
    private static readonly TimeSpan RateWindow = TimeSpan.FromMinutes(1);

    public async Task<Outcome<TranslationAttempt>> ReserveAsync(Guid userId, string provider, int characters, CancellationToken ct)
    {
        var access = await entitlements.GetUserEntitlementsAsync(userId, ct);
        var limit = limits.ForPlan(access.PlanCode);
        DomainFailure unavailable = new UnexpectedFailure(AiErrorCodes.TranslationProviderUnavailable, "Provider is unavailable.");
        if (characters <= 0) return unavailable;

        for (var retry = 0; retry < MaxAttempts; retry++)
        {
            // Every cloud admission advances the same revision, even on provider fallback.
            // Read both revisions before aggregating and commit them with the attempt.
            var providers = await db.Set<TranslationProviderSettings>()
                .Where(x => x.Name != TranslationProviderNames.Ai).OrderBy(x => x.Name).ToListAsync(ct);
            var settings = providers.FirstOrDefault(x => x.Name == provider);
            var now = clock.UtcNow.ToUniversalTime();
            try
            {
                if (settings is not { Enabled: true }) return unavailable;
                var month = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
                if (characters > limit || !await HasMonthlyBudgetAsync(userId, limit, characters, month, ct))
                    return (DomainFailure)new TooManyRequestsFailure(AiErrorCodes.TranslationQuotaExceeded,
                        "Monthly cloud translation allowance exhausted.", (int)Math.Ceiling((month.AddMonths(1) - now).TotalSeconds));
                if (!await HasCapacityAsync(settings, characters, month, now, ct)) return unavailable;

                foreach (var row in providers) row.AdvanceRevision();
                var attempt = new TranslationAttempt { UserId = userId, Provider = provider, StartedAtUtc = now, Characters = characters };
                db.Add(attempt);
                try
                {
                    await db.SaveChangesAsync(ct);
                    return attempt;
                }
                catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(e => e.Entity is TranslationProviderSettings))
                {
                    db.Entry(attempt).State = EntityState.Detached;
                }
            }
            finally
            {
                foreach (var row in providers) db.Entry(row).State = EntityState.Detached;
            }
        }
        // Never exceed the configured budget if this provider remains busy.
        return unavailable;
    }

    private async Task<bool> HasMonthlyBudgetAsync(Guid userId, int limit, int characters, DateTimeOffset month, CancellationToken ct)
    {
        var usage = await db.Set<TranslationAttempt>()
            .Where(x => x.StartedAtUtc >= month && x.StartedAtUtc < month.AddMonths(1))
            .GroupBy(_ => 1).Select(g => new
            {
                Total = g.Sum(x => (long)x.Characters),
                Personal = g.Sum(x => x.UserId == userId ? (long)x.Characters : 0L)
            }).SingleOrDefaultAsync(ct);
        return (usage?.Total ?? 0) + characters <= options.Value.MonthlyCharacterLimit &&
               (usage?.Personal ?? 0) + characters <= limit;
    }

    private async Task<bool> HasCapacityAsync(TranslationProviderSettings settings, int characters,
        DateTimeOffset month, DateTimeOffset now, CancellationToken ct)
    {
        var attempts = db.Set<TranslationAttempt>().Where(x => x.Provider == settings.Name);
        if (settings.MonthlyCharacterLimit > 0 &&
            await attempts.Where(x => x.StartedAtUtc >= month).SumAsync(x => (long)x.Characters, ct) + characters > settings.MonthlyCharacterLimit)
            return false;
        if (settings.RequestsPerMinute > 0 &&
            await attempts.CountAsync(x => x.StartedAtUtc > now - RateWindow, ct) >= settings.RequestsPerMinute)
            return false;
        if (settings.CircuitFailures <= 0) return true;
        var recent = await attempts
            .Where(x => x.StartedAtUtc > now.AddSeconds(-settings.CircuitSeconds) && x.Status != TranslationAttemptStatus.Pending)
            .OrderByDescending(x => x.StartedAtUtc).ThenByDescending(x => x.Id)
            .Take(settings.CircuitFailures).Select(x => x.Status).ToListAsync(ct);
        return recent.Count < settings.CircuitFailures || recent.Any(x => x == TranslationAttemptStatus.Success);
    }
}
