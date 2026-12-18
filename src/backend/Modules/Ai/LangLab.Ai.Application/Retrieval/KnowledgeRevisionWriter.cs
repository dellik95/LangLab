using LangLab.Content.Contracts;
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
        var count = await ReplaceAsync(document, existing, cancellationToken);
        await delivery.DeliverAsync(document.LessonId, cancellationToken);
        if (vectorIndex != null && existing.Count > 0 && existing[0].IsActive)
            await vectorIndex.EnsureAsync(existing, cancellationToken);
        return count;
    }

    // Read the optimistic write set before re-reading Content. A delayed scan can never replay a stale payload.
    public async Task<(int Chunks, bool Archived)> RefreshAsync(Guid lessonId, ILessonIndexSource catalog, CancellationToken ct)
    {
        var existing = await repository.GetActiveChunksByLessonAsync(lessonId, ct);
        var lesson = await catalog.ReadCandidateLessonsAsync([lessonId], ct).SingleOrDefaultAsync(ct);
        if (lesson is { Published: true })
            return (await ReplaceAsync(KnowledgeDocument.From(lesson), existing, ct), false);

        await RetireAsync(existing, ct);
        return (0, existing.Count > 0);
    }

    private async Task<int> ReplaceAsync(KnowledgeIndexDocument document,
        IReadOnlyList<KnowledgeChunk> existing, CancellationToken cancellationToken)
    {
        var parts = chunker.SplitIntoChunks(document.FullText);
        if (document.Complete(existing, document.Hashes(parts))) return existing.Count;

        var now = clock.UtcNow;
        foreach (var old in existing) old.Deactivate(now);

        if (parts.Count == 0)
        {
            await repository.SaveChangesAsync(cancellationToken);
            return 0;
        }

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
                now, created.Count));
        }

        await repository.AddChunksAsync(created, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return created.Count;
    }

    public async Task<int> ArchiveLessonAsync(Guid lessonId, CancellationToken cancellationToken = default)
    {
        var existing = await repository.GetActiveChunksByLessonAsync(lessonId, cancellationToken);
        await RetireAsync(existing, cancellationToken);
        await delivery.DeliverAsync(lessonId, cancellationToken);
        return existing.Count;
    }

    private async Task RetireAsync(IReadOnlyList<KnowledgeChunk> existing, CancellationToken ct)
    {
        foreach (var chunk in existing) chunk.Deactivate(clock.UtcNow);
        if (existing.Count > 0) await repository.SaveChangesAsync(ct);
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
