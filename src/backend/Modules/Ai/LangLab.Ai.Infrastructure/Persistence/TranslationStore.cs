using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.Data.SqlClient;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class TranslationStore(AiDbContext db, IMemoryCache cache, IConfiguration config, IClock? clock = null) : ITranslationStore
{
    private static readonly TimeSpan GenerationLifetime = TimeSpan.FromMinutes(20);
    private const int DefaultCacheSeconds = 600;
    private const int MinCacheSeconds = 1;
    private const int MaxCacheSeconds = 86400;
    private const string CacheSetting = "Translation:CacheSeconds";
    private static string CacheKey(Guid owner, string key) => $"translation:{owner:N}:{key}";

    // A small revision probe also enforces cross-instance invalidation and account erasure.
    public async Task<TranslationEntry?> FindAsync(Guid owner, string key, CancellationToken ct)
    {
        var cacheKey = CacheKey(owner, key);
        if (cache.TryGetValue(cacheKey, out TranslationEntry? cached) && cached is not null &&
            await db.TranslationEntries.AnyAsync(x => x.Id == cached.Id && x.Revision == cached.Revision &&
                (x.UserId == owner || x.UserId == Guid.Empty), ct))
        {
            TranslationMetrics.Lookup("cache", cached);
            return cached;
        }
        var entry = await db.TranslationEntries.AsNoTracking().Where(x => x.IdentityKey == key && (x.UserId == owner || x.UserId == Guid.Empty))
            .OrderByDescending(x => x.UserId == owner).FirstOrDefaultAsync(ct);
        if (entry is not null)
        {
            Remember(owner, key, entry);
            TranslationMetrics.Lookup("database", entry);
        }
        return entry;
    }

    public void Remember(Guid owner, string key, TranslationEntry entry) =>
        cache.Set(CacheKey(owner, key), entry, TimeSpan.FromSeconds(Math.Clamp(
            config.GetValue(CacheSetting, DefaultCacheSeconds), MinCacheSeconds, MaxCacheSeconds)));

    public Task<List<TranslationProviderSettings>> GetProvidersAsync(CancellationToken ct) =>
        db.Set<TranslationProviderSettings>().AsNoTracking().ToListAsync(ct);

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
