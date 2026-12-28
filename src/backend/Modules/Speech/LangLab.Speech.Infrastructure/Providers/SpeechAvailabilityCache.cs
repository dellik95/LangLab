using LangLab.Speech.Application.Features.Synthesis;
using Microsoft.Extensions.Caching.Hybrid;

namespace LangLab.Speech.Infrastructure.Providers;

public sealed class SpeechAvailabilityCache(HybridCache cache) : ISpeechAvailabilityCache
{
    private const string SpeechCacheTag = "speech-tts";

    private static readonly HybridCacheEntryOptions AudioCacheOptions = new()
    {
        Expiration = TimeSpan.FromHours(24),
        LocalCacheExpiration = TimeSpan.FromHours(4)
    };

    public async ValueTask<bool> EnsureAvailableAsync(string contentHash, Func<CancellationToken, ValueTask<bool>> ensureAvailable,
        CancellationToken cancellationToken)
    {
        var key = $"langlab:speech:blob:{contentHash}";
        var available = await cache.GetOrCreateAsync(key, ensureAvailable, AudioCacheOptions,
            tags: [SpeechCacheTag], cancellationToken: cancellationToken);
        if (!available)
            await cache.RemoveAsync(key, cancellationToken);
        return available;
    }
}
