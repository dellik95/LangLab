using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.Data.SqlClient;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Translation.Application.Features.Translation;
using LangLab.Translation.Domain.Entities;
using LangLab.Translation.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using LangLab.Translation.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace LangLab.Translation.Infrastructure.Persistence;

public sealed class TranslationStore(TranslationDbContext db, IMemoryCache cache, IOptions<TranslationOptions> config, IClock? clock = null) : ITranslationStore
{
    private static readonly TimeSpan GenerationLifetime = TimeSpan.FromMinutes(20);
    private static string CacheKey(Guid owner, string key) => $"translation:{owner:N}:{key}";

    // A small revision probe also enforces cross-instance invalidation and account erasure.
    public async Task<TranslationEntry?> FindAsync(Guid owner, string key, CancellationToken ct, string? standardKey = null)
    {
        var cacheKey = CacheKey(owner, key);
        var eligible = db.TranslationEntries.AsNoTracking().Where(x =>
            (x.UserId == owner && x.IdentityKey == key) ||
            (standardKey != null && x.UserId == Guid.Empty && x.IdentityKey == standardKey &&
                (x.IsManual || x.Operation == TranslationOperations.Plain)))
            .OrderByDescending(x => x.IsManual).ThenByDescending(x => x.UserId == Guid.Empty);
        if (cache.TryGetValue(cacheKey, out TranslationEntry? cached) && cached is not null)
        {
            // Probe the winning row, not just the previously cached row. Another host may have
            // published a standard translation without changing the existing private revision.
            var winner = await eligible.Select(x => new { x.Id, x.Revision }).FirstOrDefaultAsync(ct);
            if (winner?.Id == cached.Id && winner.Revision == cached.Revision)
            {
                TranslationMetrics.Lookup("cache", cached);
                return cached;
            }
            cache.Remove(cacheKey);
            if (winner is null) return null;
        }
        var entry = await eligible.FirstOrDefaultAsync(ct);
        if (entry is not null)
        {
            Remember(owner, key, entry);
            TranslationMetrics.Lookup("database", entry);
        }
        return entry;
    }

    public void Remember(Guid owner, string key, TranslationEntry entry) =>
        cache.Set(CacheKey(owner, key), entry, TimeSpan.FromSeconds(config.Value.CacheSeconds));

    public Task<TranslationEntry?> FindByRequestIdAsync(Guid owner, string requestId, CancellationToken ct) =>
        db.TranslationEntries.AsNoTracking()
            .Where(x => x.UserId == owner && x.RequestId == requestId)
            .OrderByDescending(x => x.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

    public Task<List<TranslationProviderSettings>> GetProvidersAsync(CancellationToken ct) =>
        db.Set<TranslationProviderSettings>().AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<TranslationEntry>> GetUserTranslationsAsync(Guid userId, int limit, CancellationToken ct = default) =>
        await db.TranslationEntries
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(ct);

    public async Task<bool> DeleteUserTranslationAsync(Guid userId, Guid entryId, CancellationToken ct = default)
    {
        var entry = await db.TranslationEntries
            .SingleOrDefaultAsync(t => t.Id == entryId && t.UserId == userId, ct);

        if (entry is null)
        {
            return false;
        }

        db.TranslationEntries.Remove(entry);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static string Digest(Guid owner, string key) => TranslationIdentity.Create(owner.ToString("N"), key);

    public Task<GenerationTicket?> TryStartAsync(Guid owner, string key, CancellationToken ct) =>
        GenerationWork.TryStartAsync(db, Digest(owner, key),
            clock?.UtcNow ?? DateTimeOffset.UtcNow, GenerationLifetime, IsDuplicate, ct);

    public Task AbandonAsync(GenerationTicket ticket) => GenerationWork.AbandonAsync(db, ticket);

    public async Task<bool> TryPublishAsync(GenerationTicket ticket, TranslationEntry entry, CancellationToken ct)
    {
        ticket.EnsureMatches(Digest(entry.UserId, entry.IdentityKey ?? throw new InvalidOperationException("Missing translation identity.")));
        db.TranslationEntries.Add(entry);
        try
        {
            return await GenerationWork.TryPublishAsync(db, ticket, ct);
        }
        catch (DbUpdateException ex) when (IsDuplicate(ex))
        {
            // An editor can publish a standard translation while the remote call is running.
            if (!await db.TranslationEntries.AnyAsync(e => e.UserId == entry.UserId && e.IdentityKey == entry.IdentityKey, ct))
                throw;
            return false;
        }
        finally
        {
            db.Entry(entry).State = EntityState.Detached;
        }
    }

    private static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number);
}
