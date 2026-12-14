using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.Data.SqlClient;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Application.Speech;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Speech;

public sealed class EfSpeechAudioCacheStore(ContentDbContext dbContext, IClock? clock = null) : ISpeechAudioCacheStore
{
    private static readonly TimeSpan GenerationLifetime = TimeSpan.FromMinutes(5);
    private DateTimeOffset UtcNow => clock?.UtcNow ?? DateTimeOffset.UtcNow;

    public Task<GenerationTicket?> TryStartAsync(string contentHash, CancellationToken ct) =>
        GenerationWork.TryStartAsync(dbContext, contentHash, UtcNow, GenerationLifetime,
            static ex => ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number), ct);

    public Task AbandonAsync(GenerationTicket ticket) => GenerationWork.AbandonAsync(dbContext, ticket);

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

    public async Task<bool> TryPublishAsync(
        GenerationTicket ticket, SaveSpeechAudioCommand command,
        CancellationToken cancellationToken = default)
    {
        ticket.EnsureMatches(command.ContentHash);
        var asset = command.ExistingHash is null ? null : await dbContext.SpeechAudioAssets
            .SingleOrDefaultAsync(a => a.ContentHash == command.ExistingHash, cancellationToken);
        if (command.ExistingHash is not null && asset is null) return false;
        var now = UtcNow;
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
            return await GenerationWork.TryPublishAsync(dbContext, ticket, cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            if (!await dbContext.SpeechAudioAssets.AnyAsync(a => a.ContentHash == command.ContentHash, cancellationToken))
                throw;
            return false;
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }
}
