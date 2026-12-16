using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Translation;

internal sealed class TranslationAdmission(AiDbContext db, IClock clock)
{
    private const int MaxAttempts = 8;
    private static readonly TimeSpan RateWindow = TimeSpan.FromMinutes(1);

    public async Task<TranslationAttempt?> ReserveAsync(string provider, int characters, CancellationToken ct)
    {
        for (var retry = 0; retry < MaxAttempts; retry++)
        {
            // Read the revision first. Competing inserts must advance it in the same commit.
            var settings = await db.Set<TranslationProviderSettings>().SingleOrDefaultAsync(p => p.Name == provider, ct);
            if (settings is null) return null;
            var now = clock.UtcNow;
            try
            {
                if (!settings.Enabled || !await HasCapacityAsync(settings, characters, now, ct)) return null;
                settings.AdvanceRevision();
                var attempt = new TranslationAttempt { Provider = provider, StartedAtUtc = now, Characters = characters };
                db.Add(attempt);
                try
                {
                    await db.SaveChangesAsync(ct);
                    return attempt;
                }
                catch (DbUpdateConcurrencyException ex) when (ex.Entries.Any(e => e.Entity == settings))
                {
                    db.Entry(attempt).State = EntityState.Detached;
                }
            }
            finally
            {
                db.Entry(settings).State = EntityState.Detached;
            }
        }
        // Never exceed the configured budget if this provider remains busy.
        return null;
    }

    private async Task<bool> HasCapacityAsync(TranslationProviderSettings settings, int characters,
        DateTimeOffset now, CancellationToken ct)
    {
        var attempts = db.Set<TranslationAttempt>().Where(x => x.Provider == settings.Name);
        var month = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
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
