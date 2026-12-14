using LangLab.BuildingBlocks.Infrastructure.Caching;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class RedisIdentityCache(IConfiguration configuration, ILogger<RedisIdentityCache> logger)
    : RedisGenerationStore(configuration, logger, configuration["IdentityCache:Prefix"] ?? "langlab:identity:v1",
        TimeSpan.FromMinutes(10))
{
    internal static readonly TimeSpan SnapshotLifetime = TimeSpan.FromSeconds(30);

    internal Task<string?> SnapshotKeyAsync(string scope, Guid userId, CancellationToken ct) =>
        ReadGenerationAsync($"{scope}:{userId:N}", ct);

    internal Task InvalidateAsync(string scope, Guid userId) => InvalidateGenerationAsync($"{scope}:{userId:N}");
}
