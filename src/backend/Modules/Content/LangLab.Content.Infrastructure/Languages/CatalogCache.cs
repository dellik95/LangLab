using LangLab.BuildingBlocks.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace LangLab.Content.Infrastructure.Languages;

public sealed class CatalogCache(IConfiguration configuration, HybridCache cache, ILogger<CatalogCache> logger)
    : RedisGenerationStore(configuration, logger, configuration["CatalogCache:Prefix"] ?? "langlab:content:v2",
        TimeSpan.FromSeconds(30))
{
    private static readonly HybridCacheEntryOptions Options = new()
    {
        Expiration = TimeSpan.FromSeconds(30),
        LocalCacheExpiration = TimeSpan.FromSeconds(30)
    };
    private string localGeneration = Guid.NewGuid().ToString("N");

    public async Task<T> ReadAsync<T>(string key, Func<CancellationToken, ValueTask<T>> load, CancellationToken ct)
    {
        var generation = IsConfigured
            ? await ReadGenerationAsync(ContentCacheKeys.CatalogTag, ct)
            : Volatile.Read(ref localGeneration);
        if (generation is null) return await load(ct);
        return await cache.GetOrCreateAsync($"{generation}:{key}", load, Options,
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
