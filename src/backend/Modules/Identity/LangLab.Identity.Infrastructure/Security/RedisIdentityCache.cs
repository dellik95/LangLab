using LangLab.BuildingBlocks.Infrastructure.Caching;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class RedisIdentityCache(IOptions<IdentityCacheOptions> settings, ILogger<RedisIdentityCache> logger)
    : RedisGenerationStore(settings.Value, logger, TimeSpan.FromSeconds(settings.Value.SnapshotSeconds))
{
    internal readonly TimeSpan SnapshotLifetime = TimeSpan.FromSeconds(settings.Value.SnapshotSeconds);

    internal Task<string?> SnapshotKeyAsync(string scope, Guid userId, CancellationToken ct) =>
        ReadGenerationAsync($"{scope}:{userId:N}", ct);

    internal Task InvalidateAsync(string scope, Guid userId) => InvalidateGenerationAsync($"{scope}:{userId:N}");
}
