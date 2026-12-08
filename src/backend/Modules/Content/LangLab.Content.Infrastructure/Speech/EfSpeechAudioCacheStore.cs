using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Application.Speech;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Speech;

public sealed class EfSpeechAudioCacheStore(ContentDbContext dbContext) : ISpeechAudioCacheStore
{
    public Task<IAsyncDisposable> LockAsync(string contentHash, CancellationToken cancellationToken) =>
        CacheGenerationLock.AcquireAsync(dbContext, $"speech:{contentHash}", cancellationToken);

    public async Task<CachedSpeechAudioDto?> FindByHashAsync(
        string contentHash, string legacyHash, string provider,
        CancellationToken cancellationToken = default)
    {
        var item = await dbContext.SpeechAudioAssets
            .AsNoTracking()
            .Where(a => (a.ContentHash == contentHash || a.ContentHash == legacyHash) && a.Provider == provider && a.ByteSize > 0)
            .OrderByDescending(a => a.ContentHash == contentHash)
            .Select(a => new CachedSpeechAudioDto(a.ContentHash, a.ContentType, a.AudioData))
            .FirstOrDefaultAsync(cancellationToken);

        return item;
    }

    public async Task<IReadOnlySet<string>> GetExistingHashesAsync(
        IEnumerable<string> contentHashes, string provider,
        CancellationToken cancellationToken = default)
    {
        var unique = contentHashes
            .Where(h => !string.IsNullOrWhiteSpace(h))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (unique.Length == 0)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        var existing = await dbContext.SpeechAudioAssets
            .AsNoTracking()
            .Where(a => unique.Contains(a.ContentHash) && a.Provider == provider && a.AudioData.Length == 0 && a.ByteSize > 0)
            .Select(a => a.ContentHash)
            .ToListAsync(cancellationToken);

        return existing.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task SaveAsync(
        SaveSpeechAudioCommand command,
        CancellationToken cancellationToken = default)
    {
        var asset = command.ExistingHash is null ? null : await dbContext.SpeechAudioAssets
            .SingleAsync(a => a.ContentHash == command.ExistingHash, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (asset is null)
        {
            asset = SpeechAudioAsset.Create(command.ContentHash, command.Language, command.Voice,
                command.NormalizedText, command.ContentType, [], command.Provider, now);
            dbContext.SpeechAudioAssets.Add(asset);
        }
        asset.RecordBlob(command.ContentHash, command.ByteSize, now);
        var entry = dbContext.Entry(asset);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }
}
