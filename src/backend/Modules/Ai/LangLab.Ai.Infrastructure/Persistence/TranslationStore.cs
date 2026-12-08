using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class TranslationStore(AiDbContext db, IMemoryCache cache, IConfiguration config) : ITranslationStore
{
    // A small revision probe also enforces cross-instance invalidation and account erasure.
    public async Task<TranslationEntry?> FindAsync(Guid owner, string key, CancellationToken ct)
    {
        var cacheKey = $"translation:{owner:N}:{key}";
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
        cache.Set($"translation:{owner:N}:{key}", entry, TimeSpan.FromSeconds(Math.Clamp(config.GetValue("Translation:CacheSeconds", 600), 1, 86400)));

    public Task<List<TranslationProviderSettings>> GetProvidersAsync(CancellationToken ct) =>
        db.Set<TranslationProviderSettings>().AsNoTracking().ToListAsync(ct);

    public Task<IAsyncDisposable> LockAsync(Guid owner, string key, CancellationToken ct) =>
        CacheGenerationLock.AcquireAsync(db, $"translation:{owner:N}:{key}", ct);
}
