using System.Security.Cryptography;
using System.Text;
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
    private const int MaxChunkTokens = 220;
    private const int OverlapTokens = 30;
    private const int MaxChunksPerLesson = 24;
    private const double RrfK = 60.0;

    public async Task<int> UpsertLessonAsync(KnowledgeIndexDocument document, CancellationToken cancellationToken = default)
    {
        var existing = await repository.GetActiveChunksByLessonAsync(document.LessonId, cancellationToken);
        var parts = SplitIntoChunks(document.FullText);
        var hashes = parts.Select(part => ComputeSha256($"{document.TargetLanguage}|{document.Title}|{part}")).ToArray();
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
            var hash = ComputeSha256($"{document.TargetLanguage}|{document.Title}|{part}");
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

    /// <summary>
    /// Splits lesson content on paragraph/section boundaries first, then sentence boundaries,
    /// capping each chunk at <see cref="MaxChunkTokens"/> with clean trailing sentence/word overlap.
    /// </summary>
    private List<string> SplitIntoChunks(string text)
    {
        var raw = (text ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Trim();
        if (raw.Length < 10)
        {
            return [];
        }

        if (CountTokens(raw) <= MaxChunkTokens)
        {
            return [MultiWhitespaceRegex().Replace(raw, " ")];
        }

        // 1. Split into paragraphs, then subdivide overly long paragraphs into sentences
        var units = new List<string>();
        foreach (var paragraph in ParagraphSplitRegex().Split(raw))
        {
            var cleaned = MultiWhitespaceRegex().Replace(paragraph.Trim(), " ");
            if (string.IsNullOrWhiteSpace(cleaned))
            {
                continue;
            }

            if (CountTokens(cleaned) <= MaxChunkTokens)
            {
                units.Add(cleaned);
                continue;
            }

            foreach (var sentence in SentenceSplitRegex().Split(cleaned))
            {
                var trimmedSentence = sentence.Trim();
                if (string.IsNullOrWhiteSpace(trimmedSentence))
                {
                    continue;
                }

                if (CountTokens(trimmedSentence) <= MaxChunkTokens)
                {
                    units.Add(trimmedSentence);
                }
                else
                {
                    units.AddRange(SplitOversizedUnitByWords(trimmedSentence));
                }
            }
        }

        if (units.Count == 0)
        {
            return [];
        }

        // 2. Pack units into token-capped chunks with clean boundary overlap
        var chunks = new List<string>();
        var current = new List<string>();
        var currentTokens = 0;

        foreach (var unit in units)
        {
            var unitTokens = CountTokens(unit);
            if (current.Count > 0 && currentTokens + unitTokens > MaxChunkTokens)
            {
                chunks.Add(string.Join(" ", current));
                if (chunks.Count >= MaxChunksPerLesson)
                {
                    break;
                }

                // Retain trailing units within OverlapTokens for cross-boundary continuity
                var overlap = new List<string>();
                var overlapCount = 0;
                for (var i = current.Count - 1; i >= 0; i--)
                {
                    var t = CountTokens(current[i]);
                    if (overlapCount + t > OverlapTokens)
                    {
                        break;
                    }
                    overlap.Insert(0, current[i]);
                    overlapCount += t;
                }

                current = overlap;
                currentTokens = overlapCount;
            }

            current.Add(unit);
            currentTokens += unitTokens;
        }

        if (current.Count > 0 && chunks.Count < MaxChunksPerLesson)
        {
            var finalChunk = string.Join(" ", current);
            if (chunks.Count == 0 || !string.Equals(chunks[^1], finalChunk, StringComparison.Ordinal))
            {
                chunks.Add(finalChunk);
            }
        }

        return chunks;
    }

    private IEnumerable<string> SplitOversizedUnitByWords(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var buf = new List<string>();
        var tokens = 0;
        foreach (var word in words)
        {
            var wt = Math.Max(1, CountTokens(word));
            if (buf.Count > 0 && tokens + wt > MaxChunkTokens)
            {
                yield return string.Join(" ", buf);
                buf.Clear();
                tokens = 0;
            }
            buf.Add(word);
            tokens += wt;
        }
        if (buf.Count > 0)
        {
            yield return string.Join(" ", buf);
        }
    }

    private int CountTokens(string text) =>
        tokenCounter is not null
            ? tokenCounter.CountTokens(text)
            : Math.Max(1, (text.Length + 3) / 4);

    private static List<string> Tokenize(string text) =>
        WordRegex()
            .Matches(text.ToLowerInvariant())
            .Select(m => m.Value)
            .Where(w => w.Length >= 2)
            .Take(200)
            .ToList();

    private static string ComputeSha256(string input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

    [GeneratedRegex(@"[\p{L}\p{N}]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex WordRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex MultiWhitespaceRegex();

    [GeneratedRegex(@"\n{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex ParagraphSplitRegex();

    [GeneratedRegex(@"(?<=[\.\!\?])\s+", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceSplitRegex();
}
