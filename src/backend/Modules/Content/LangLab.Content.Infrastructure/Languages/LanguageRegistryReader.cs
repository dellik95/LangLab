using System.Text.Json;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace LangLab.Content.Infrastructure.Languages;

public static class ContentCacheKeys
{
    public const string ActiveLanguagesKey = "langlab:content:languages:active";
    public const string LanguagesTag = "languages";
    public const string CatalogTag = "catalog";
    public const int LanguagesTtlMinutes = 30;
    public const int CatalogTtlMinutes = 5;
}

public sealed class LanguageRegistryReader(
    ContentDbContext dbContext,
    HybridCache cache) : ILanguageRegistryReader
{
    private static readonly HybridCacheEntryOptions CacheOptions = new()
    {
        Expiration = TimeSpan.FromMinutes(ContentCacheKeys.LanguagesTtlMinutes)
    };

    public async Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken cancellationToken = default)
    {
        return await cache.GetOrCreateAsync(
            ContentCacheKeys.ActiveLanguagesKey,
            async ct =>
            {
                var entities = await dbContext.Languages
                    .AsNoTracking()
                    .Where(l => l.IsEnabled)
                    .OrderBy(l => l.Code)
                    .ToListAsync(ct);

                return (IReadOnlyList<LanguageProfileDto>)entities.Select(Map).ToArray();
            },
            CacheOptions,
            tags: [ContentCacheKeys.LanguagesTag],
            cancellationToken: cancellationToken);
    }

    public async Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var active = await GetActiveLanguagesAsync(cancellationToken);
        return active.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));
    }

    private static LanguageProfileDto Map(Language entity)
    {
        var displayNames = JsonSerializer.Deserialize<Dictionary<string, string>>(entity.DisplayNamesJson)
            ?? new Dictionary<string, string>();
        var specialChars = JsonSerializer.Deserialize<List<string>>(entity.SpecialCharsJson)
            ?? [];

        return new LanguageProfileDto(
            entity.Code.Value,
            entity.DefaultVariant,
            entity.NativeName,
            displayNames,
            entity.IsEnabled,
            entity.LevelScale,
            entity.WritingDirection.ToString().ToLowerInvariant(),
            entity.AccentColor,
            specialChars,
            entity.TtsVoice,
            entity.SttLocale,
            entity.NormalizationProfile);
    }
}
