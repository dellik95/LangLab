using LangLab.Ai.Application.Common.Abstractions;
using Microsoft.Extensions.Caching.Memory;

namespace LangLab.Ai.Infrastructure.Options;

public sealed class AiAvailabilityChecker(
    IAiRuntimeCatalog runtimeCatalog,
    IMemoryCache cache) : IAiAvailabilityChecker
{
    private const string AvailabilityCacheKey = "ai:runtime:provider-available";
    private static readonly TimeSpan ProviderAvailabilityCacheTtl = TimeSpan.FromSeconds(15);

    public async Task<bool> IsProviderAvailableAsync(CancellationToken cancellationToken = default)
    {
        if (cache.TryGetValue(AvailabilityCacheKey, out bool cached))
        {
            return cached;
        }

        var runtime = await runtimeCatalog.GetRuntimeAsync(cancellationToken);
        var active = runtime.Providers.FirstOrDefault(p => p.IsActive);
        var available = active is not null && active.IsConfigured && active.Reachable != false;

        cache.Set(AvailabilityCacheKey, available, ProviderAvailabilityCacheTtl);
        return available;
    }

    public void InvalidateCache() => cache.Remove(AvailabilityCacheKey);
}
