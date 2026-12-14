using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class CachedUserSessionProfileReader(
    IdentityDbContext dbContext,
    IMemoryCache cache) : IUserSessionProfileReader
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);

    public async Task<UserSessionProfileSnapshot?> GetAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = BuildCacheKey(userId);
        if (cache.TryGetValue(cacheKey, out UserSessionProfileSnapshot? cached) && cached is not null)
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

        cache.Set(cacheKey, snapshot, CacheTtl);
        return snapshot;
    }

    public void InvalidateCache(Guid userId) => cache.Remove(BuildCacheKey(userId));

    private static string BuildCacheKey(Guid userId) => $"user-session-profile:v1:{userId:N}";

    private static string NormalizeLocale(string? locale) =>
        string.Equals(locale?.Trim(), DefaultLocales.English, StringComparison.OrdinalIgnoreCase)
            ? DefaultLocales.English
            : DefaultLocales.Ukrainian;
}
