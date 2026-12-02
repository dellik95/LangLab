using LangLab.Content.Contracts;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Speech;

public sealed class EfSpeechAudioCacheStore(ContentDbContext dbContext) : ISpeechAudioCacheStore
{
    public async Task<CachedSpeechAudioDto?> FindByHashAsync(
        string contentHash,
        CancellationToken cancellationToken = default)
    {
        var item = await dbContext.SpeechAudioAssets
            .AsNoTracking()
            .Where(a => a.ContentHash == contentHash)
            .Select(a => new CachedSpeechAudioDto(a.ContentHash, a.ContentType, a.AudioData))
            .SingleOrDefaultAsync(cancellationToken);

        return item;
    }

    public async Task<IReadOnlySet<string>> GetExistingHashesAsync(
        IEnumerable<string> contentHashes,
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
            .Where(a => unique.Contains(a.ContentHash))
            .Select(a => a.ContentHash)
            .ToListAsync(cancellationToken);

        return existing.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task SaveAsync(
        SaveSpeechAudioCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.AudioData.Length == 0)
        {
            return;
        }

        var exists = await dbContext.SpeechAudioAssets
            .AsNoTracking()
            .AnyAsync(a => a.ContentHash == command.ContentHash, cancellationToken);

        if (exists)
        {
            return;
        }

        var asset = SpeechAudioAsset.Create(
            command.ContentHash,
            command.Language,
            command.Voice,
            command.NormalizedText,
            command.ContentType,
            command.AudioData,
            command.Provider,
            DateTimeOffset.UtcNow);

        dbContext.SpeechAudioAssets.Add(asset);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Concurrent insert of the same contentHash is safely idempotent
            dbContext.Entry(asset).State = EntityState.Detached;
        }
    }

    public async Task<IReadOnlyList<string>> GetCourseListenableTextsAsync(
        Guid courseId,
        CancellationToken cancellationToken = default)
    {
        var lessonIds = await dbContext.Lessons
            .AsNoTracking()
            .Where(l => dbContext.Modules.Any(m => m.Id == l.ModuleId && m.CourseId == courseId))
            .Select(l => l.Id)
            .ToListAsync(cancellationToken);

        if (lessonIds.Count == 0)
        {
            return [];
        }

        var lexemes = await dbContext.LessonLexemes
            .AsNoTracking()
            .Where(ll => lessonIds.Contains(ll.LessonId))
            .Join(
                dbContext.Lexemes.AsNoTracking(),
                ll => ll.LexemeId,
                lex => lex.Id,
                (ll, lex) => new { lex.Lemma, ll.ContextExample })
            .ToListAsync(cancellationToken);

        var texts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in lexemes)
        {
            if (!string.IsNullOrWhiteSpace(item.Lemma))
                texts.Add(item.Lemma.Trim());
            if (!string.IsNullOrWhiteSpace(item.ContextExample))
                texts.Add(item.ContextExample.Trim());
        }

        return texts.ToArray();
    }
}
