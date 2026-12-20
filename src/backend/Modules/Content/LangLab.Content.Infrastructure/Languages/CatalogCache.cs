using LangLab.BuildingBlocks.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace LangLab.Content.Infrastructure.Languages;

public sealed class CatalogCache(IOptions<CatalogCacheOptions> settings, HybridCache cache, ILogger<CatalogCache> logger)
    : RedisGenerationStore(settings.Value, logger, TimeSpan.FromSeconds(settings.Value.SnapshotSeconds))
{
    private readonly HybridCacheEntryOptions entryOptions = new()
    {
        Expiration = TimeSpan.FromSeconds(settings.Value.SnapshotSeconds),
        LocalCacheExpiration = TimeSpan.FromSeconds(settings.Value.SnapshotSeconds)
    };
    private string localGeneration = Guid.NewGuid().ToString("N");

    public async Task<T> ReadAsync<T>(string key, Func<CancellationToken, ValueTask<T>> load, CancellationToken ct)
    {
        var generation = IsConfigured
            ? await ReadGenerationAsync(ContentCacheKeys.CatalogTag, ct)
            : Volatile.Read(ref localGeneration);
        if (generation is null) return await load(ct);
        return await cache.GetOrCreateAsync($"{generation}:{key}", load, entryOptions,
            tags: [ContentCacheKeys.CatalogTag], cancellationToken: ct);
    }

    public async ValueTask InvalidateAsync()
    {
        // Rotation after commit also fences an in-flight fill on another host.
        if (IsConfigured) await InvalidateGenerationAsync(ContentCacheKeys.CatalogTag);
        else Interlocked.Exchange(ref localGeneration, Guid.NewGuid().ToString("N"));
        await cache.RemoveByTagAsync(ContentCacheKeys.CatalogTag, CancellationToken.None);
    }
}
