using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Ai.Application.Retrieval;

/// <summary>
/// Indexes published lesson revisions into deduplicated, boundary-aware, language-isolated KnowledgeChunks
/// and retrieves grounded lessons through Hybrid Search (VectorStore + Full-Text with Reciprocal Rank Fusion).
/// </summary>
public sealed partial class KnowledgeRetrievalService(
    IKnowledgeRepository repository,
    IClock clock,
    IKnowledgeSearchReader searchReader,
    IKnowledgeVectorIndex? vectorIndex = null,
    ITokenCounter? tokenCounter = null) : IKnowledgeIndexSynchronizer
{
    private readonly KnowledgeChunker chunker = new(tokenCounter);
    private const double RrfK = 60.0;

    public async Task<int> UpsertLessonAsync(KnowledgeIndexDocument document, CancellationToken cancellationToken = default)
    {
        var existing = await repository.GetActiveChunksByLessonAsync(document.LessonId, cancellationToken);
        var parts = chunker.SplitIntoChunks(document.FullText);
        var hashes = parts.Select(part => KnowledgeChunker.Fingerprint(document.TargetLanguage, document.Title, part)).ToArray();
        if (existing.Count == hashes.Length && existing.All(c => c.CourseId == document.CourseId &&
            c.RevisionId == document.RevisionId && c.Visibility == document.Visibility &&
            c.InstructionLocale == document.InstructionLocale && c.LevelCode == document.LevelCode) &&
            existing.Select(c => c.TextHash).Order().SequenceEqual(hashes.Order()))
        {
            if (vectorIndex is not null) await vectorIndex.EnsureAsync(existing, cancellationToken);
            return existing.Count;
        }

        foreach (var old in existing)
        {
            old.Deactivate();
        }

        if (parts.Count == 0)
        {
            await repository.SaveChangesAsync(cancellationToken);
            if (vectorIndex is not null) await vectorIndex.RemoveAsync(existing, cancellationToken);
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
        if (vectorIndex is not null) await vectorIndex.EnsureAsync(created, cancellationToken);
        if (vectorIndex is not null) await vectorIndex.RemoveAsync(existing, cancellationToken);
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
        if (vectorIndex is not null) await vectorIndex.RemoveAsync(existing, cancellationToken);
        return existing.Count;
    }

    public async Task<IReadOnlyList<KnowledgeSearchHitDto>> SearchAsync(
        string query,
        string targetLanguage,
        bool includePremium,
        int topK = 5,
        CancellationToken cancellationToken = default,
        bool useVectors = false)
    {
        var cleanQuery = (query ?? string.Empty).Trim();
        if (cleanQuery.Length is < 2 or > 4000)
        {
            return [];
        }

        var lang = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant();
        topK = Math.Clamp(topK, 1, 12);

        IReadOnlyList<KnowledgeSearchHitDto> vectorHits = [];
        if (useVectors && vectorIndex is not null)
        {
            var candidateLimit = Math.Min(20, topK * 2);
            var ids = await vectorIndex.SearchAsync(cleanQuery, lang, includePremium, candidateLimit, cancellationToken);
            if (ids.Count > 0)
            {
                vectorHits = await searchReader.ResolveAsync(ids, lang, includePremium, candidateLimit, cancellationToken);
            }
        }

        var lexicalHits = await searchReader.FullTextAsync(cleanQuery, lang, includePremium, Math.Min(20, topK * 2), cancellationToken);

        if (vectorHits.Count == 0)
        {
            return lexicalHits.Take(topK).ToArray();
        }

        if (lexicalHits.Count == 0)
        {
            return vectorHits.Take(topK).ToArray();
        }

        return FuseWithReciprocalRank(vectorHits, lexicalHits, topK);
    }

    public Task<KnowledgeIndexStatsDto> GetStatsAsync(CancellationToken ct = default) => repository.GetStatsAsync(ct);

    /// <summary>
    /// Combines semantic vector hits and lexical full-text hits using Reciprocal Rank Fusion (RRF),
    /// preserving deduplication by ChunkId and boosting chunks found by both retrievers.
    /// </summary>
    private static IReadOnlyList<KnowledgeSearchHitDto> FuseWithReciprocalRank(
        IReadOnlyList<KnowledgeSearchHitDto> vectorHits,
        IReadOnlyList<KnowledgeSearchHitDto> lexicalHits,
        int topK)
    {
        var scores = new Dictionary<Guid, double>();
        var items = new Dictionary<Guid, KnowledgeSearchHitDto>();

        for (var i = 0; i < vectorHits.Count; i++)
        {
            var hit = vectorHits[i];
            items[hit.ChunkId] = hit;
            scores[hit.ChunkId] = scores.GetValueOrDefault(hit.ChunkId) + (1.0 / (RrfK + i + 1));
        }

        for (var i = 0; i < lexicalHits.Count; i++)
        {
            var hit = lexicalHits[i];
            items.TryAdd(hit.ChunkId, hit);
            scores[hit.ChunkId] = scores.GetValueOrDefault(hit.ChunkId) + (1.0 / (RrfK + i + 1));
        }

        return scores
            .OrderByDescending(kv => kv.Value)
            .Take(topK)
            .Select(kv => items[kv.Key] with { Score = Math.Round(kv.Value, 6) })
            .ToArray();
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
