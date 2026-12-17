using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Ai.Application.Retrieval;

internal sealed partial class KnowledgeRevisionWriter(
    IKnowledgeRepository repository, IClock clock, IKnowledgeVectorIndex? vectorIndex, ITokenCounter? tokenCounter)
{
    private readonly KnowledgeChunker chunker = new(tokenCounter);
    private readonly KnowledgeVectorDelivery delivery = new(repository, vectorIndex);

    public async Task<int> UpsertLessonAsync(KnowledgeIndexDocument document, CancellationToken cancellationToken = default)
    {
        var existing = await repository.GetActiveChunksByLessonAsync(document.LessonId, cancellationToken);
        var parts = chunker.SplitIntoChunks(document.FullText);
        var hashes = parts.Select(part => KnowledgeChunker.Fingerprint(document.TargetLanguage, document.Title, part)).ToArray();
        if (existing.Count == hashes.Length && existing.All(c => c.CourseId == document.CourseId &&
            c.RevisionId == document.RevisionId && c.Visibility == document.Visibility &&
            c.TargetLanguage == document.TargetLanguage && c.Title == document.Title &&
            c.TextHash == KnowledgeChunker.Fingerprint(c.TargetLanguage, c.Title, c.ContentText) &&
            c.InstructionLocale == document.InstructionLocale && c.LevelCode == document.LevelCode) &&
            existing.Select(c => c.TextHash).Order().SequenceEqual(hashes.Order()))
        {
            await delivery.DeliverAsync(document.LessonId, cancellationToken);
            if (vectorIndex != null) await vectorIndex.EnsureAsync(existing, cancellationToken);
            return existing.Count;
        }

        foreach (var old in existing)
        {
            old.Deactivate();
        }

        if (parts.Count == 0)
        {
            await repository.SaveChangesAsync(cancellationToken);
            await delivery.DeliverAsync(document.LessonId, cancellationToken);
            return 0;
        }

        var now = clock.UtcNow;
        var created = new List<KnowledgeChunk>(parts.Count);
        foreach (var part in parts)
        {
            var hash = KnowledgeChunker.Fingerprint(document.TargetLanguage, document.Title, part);
            var tokens = Tokenize(document.Title + " " + part);
            var tokensJson = JsonSerializer.Serialize(tokens);

            created.Add(KnowledgeChunk.Create(
                document.CourseId,
                document.LessonId,
                document.RevisionId,
                document.TargetLanguage,
                document.InstructionLocale,
                document.LevelCode,
                document.Visibility,
                document.Title,
                part,
                hash,
                tokensJson,
                now));
        }

        await repository.AddChunksAsync(created, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        await delivery.DeliverAsync(document.LessonId, cancellationToken);
        return created.Count;
    }

    public async Task<int> ArchiveLessonAsync(Guid lessonId, CancellationToken cancellationToken = default)
    {
        var existing = await repository.GetActiveChunksByLessonAsync(lessonId, cancellationToken);
        foreach (var chunk in existing)
        {
            chunk.Deactivate();
        }

        await repository.SaveChangesAsync(cancellationToken);
        await delivery.DeliverAsync(lessonId, cancellationToken);
        return existing.Count;
    }

    private const int MinimumTokenLength = 2;
    private const int MaxTokensPerChunk = 200;

    private static List<string> Tokenize(string text) =>
        WordRegex()
            .Matches(text.ToLowerInvariant())
            .Select(m => m.Value)
            .Where(w => w.Length >= MinimumTokenLength)
            .Take(MaxTokensPerChunk)
            .ToList();

    [GeneratedRegex(@"[\p{L}\p{N}]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex WordRegex();
}
