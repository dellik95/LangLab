using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class CachedUserSessionProfileReader(
    IdentityDbContext dbContext,
    IMemoryCache cache,
    RedisIdentityCache? generations = null) : IUserSessionProfileReader
{
    private const string Scope = "session-profile";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);

    public async Task<UserSessionProfileSnapshot?> GetAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = generations is null ? null : await generations.SnapshotKeyAsync(Scope, userId, cancellationToken);
        if (cacheKey is not null && cache.TryGetValue(cacheKey, out UserSessionProfileSnapshot? cached) && cached is not null)
        {
            return cached;
        }

        var row = await dbContext.UserProfiles
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => new { p.UiLocale, p.ActiveTargetLanguage, p.Timezone })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var snapshot = new UserSessionProfileSnapshot(
            NormalizeLocale(row.UiLocale),
            string.IsNullOrWhiteSpace(row.ActiveTargetLanguage) ? DefaultLocales.Spanish : row.ActiveTargetLanguage.Trim().ToLowerInvariant(),
            string.IsNullOrWhiteSpace(row.Timezone) ? OnboardingConstants.DefaultTimezone : row.Timezone.Trim());

        if (cacheKey is not null) cache.Set(cacheKey, snapshot, CacheTtl);
        return snapshot;
    }

    public Task InvalidateCacheAsync(Guid userId) =>
        generations?.InvalidateAsync(Scope, userId) ?? Task.CompletedTask;

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale?.Trim(), DefaultLocales.English, StringComparison.OrdinalIgnoreCase)
            ? DefaultLocales.English
            : DefaultLocales.Ukrainian;
}
