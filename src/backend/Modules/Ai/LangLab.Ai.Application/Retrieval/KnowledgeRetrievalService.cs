using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Ai.Application.Retrieval;

public sealed record KnowledgeIndexStatsDto(
    int TotalActiveChunks,
    int TotalInactiveChunks,
    int DistinctLessons,
    DateTimeOffset? LastIndexedAtUtc);

public interface IKnowledgeRepository
{
    Task<IReadOnlyList<KnowledgeChunk>> GetActiveChunksByLessonAsync(Guid lessonId, CancellationToken ct = default);
    Task<IReadOnlyList<KnowledgeChunk>> GetSearchableChunksAsync(string targetLanguage, bool includePremium, CancellationToken ct = default);
    Task AddChunksAsync(IEnumerable<KnowledgeChunk> chunks, CancellationToken ct = default);
    Task<KnowledgeIndexStatsDto> GetStatsAsync(CancellationToken ct = default);
    Task AddWorkflowRunAsync(AgentWorkflowRun run, CancellationToken ct = default);
    Task<IReadOnlyList<AgentWorkflowRun>> GetRecentWorkflowRunsAsync(Guid userId, int limit, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

/// <summary>
/// Indexes published lesson revisions into deduplicated, language-isolated KnowledgeChunks
/// and performs hybrid lexical + TF-IDF cosine retrieval with strict archival & visibility filtering (#56 [X07]).
/// </summary>
public sealed partial class KnowledgeRetrievalService(
    IKnowledgeRepository repository,
    IClock clock) : IKnowledgeIndexSynchronizer
{
    private const int ChunkSizeChars = 650;
    private const int ChunkOverlapChars = 100;

    public async Task<int> UpsertLessonAsync(KnowledgeIndexDocument document, CancellationToken cancellationToken = default)
    {
        var existing = await repository.GetActiveChunksByLessonAsync(document.LessonId, cancellationToken);
        foreach (var old in existing)
        {
            old.Deactivate();
        }

        var parts = SplitIntoChunks(document.FullText);
        if (parts.Count == 0)
        {
            await repository.SaveChangesAsync(cancellationToken);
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
        return existing.Count;
    }

    public async Task<IReadOnlyList<KnowledgeSearchHitDto>> SearchAsync(
        string query,
        string targetLanguage,
        bool includePremium,
        int topK = 5,
        CancellationToken cancellationToken = default)
    {
        var cleanQuery = (query ?? string.Empty).Trim();
        if (cleanQuery.Length < 2)
        {
            return [];
        }

        var lang = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant();
        var candidates = await repository.GetSearchableChunksAsync(lang, includePremium, cancellationToken);
        if (candidates.Count == 0)
        {
            return [];
        }

        var queryTokens = Tokenize(cleanQuery);
        if (queryTokens.Count == 0)
        {
            return [];
        }

        var docCount = candidates.Count;
        var parsedDocs = candidates.Select(c =>
        {
            var toks = ParseTokens(c.TokensJson, c.Title + " " + c.ContentText);
            return (Chunk: c, Tokens: toks, Distinct: toks.ToHashSet(StringComparer.OrdinalIgnoreCase));
        }).ToArray();

        // Compute inverse document frequency (IDF) for query terms
        var idf = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var qt in queryTokens.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var df = parsedDocs.Count(d => d.Distinct.Contains(qt));
            idf[qt] = Math.Log((docCount + 1.0) / (df + 1.0)) + 1.0;
        }

        var scored = new List<(KnowledgeChunk Chunk, double Score)>();
        foreach (var doc in parsedDocs)
        {
            double score = 0;
            foreach (var qt in queryTokens)
            {
                if (doc.Distinct.Contains(qt))
                {
                    var tf = 1.0 + Math.Log(Math.Max(1, doc.Tokens.Count(t => t.Equals(qt, StringComparison.OrdinalIgnoreCase))));
                    score += tf * idf[qt];
                }
                else if (doc.Chunk.ContentText.Contains(qt, StringComparison.OrdinalIgnoreCase)
                    || doc.Chunk.Title.Contains(qt, StringComparison.OrdinalIgnoreCase))
                {
                    score += 0.45 * idf[qt];
                }
            }

            // Phrase match bonus
            if (doc.Chunk.Title.Contains(cleanQuery, StringComparison.OrdinalIgnoreCase))
            {
                score += 3.0;
            }
            else if (doc.Chunk.ContentText.Contains(cleanQuery, StringComparison.OrdinalIgnoreCase))
            {
                score += 1.8;
            }

            if (score > 0.05)
            {
                scored.Add((doc.Chunk, Math.Round(score, 3)));
            }
        }

        return scored
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Chunk.IndexedAtUtc)
            .Take(Math.Clamp(topK, 1, 12))
            .Select(x => new KnowledgeSearchHitDto(
                x.Chunk.Id,
                x.Chunk.CourseId,
                x.Chunk.LessonId,
                x.Chunk.RevisionId,
                x.Chunk.TargetLanguage,
                x.Chunk.LevelCode,
                x.Chunk.Title,
                x.Chunk.ContentText.Length > 260 ? x.Chunk.ContentText[..260] + "..." : x.Chunk.ContentText,
                x.Score))
            .ToArray();
    }

    public Task<KnowledgeIndexStatsDto> GetStatsAsync(CancellationToken ct = default) => repository.GetStatsAsync(ct);

    private static List<string> SplitIntoChunks(string text)
    {
        var clean = MultiWhitespaceRegex().Replace((text ?? string.Empty).Trim(), " ");
        if (clean.Length < 10) return [];
        if (clean.Length <= ChunkSizeChars) return [clean];

        var chunks = new List<string>();
        var pos = 0;
        while (pos < clean.Length && chunks.Count < 16)
        {
            var len = Math.Min(ChunkSizeChars, clean.Length - pos);
            chunks.Add(clean.Substring(pos, len).Trim());
            if (pos + len >= clean.Length) break;
            pos += ChunkSizeChars - ChunkOverlapChars;
        }
        return chunks;
    }

    private static List<string> Tokenize(string text) =>
        WordRegex()
            .Matches(text.ToLowerInvariant())
            .Select(m => m.Value)
            .Where(w => w.Length >= 2)
            .Take(200)
            .ToList();

    private static List<string> ParseTokens(string json, string fallback)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<List<string>>(json);
            if (parsed is { Count: > 0 }) return parsed;
        }
        catch { /* fallback */ }
        return Tokenize(fallback);
    }

    private static string ComputeSha256(string input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

    [GeneratedRegex(@"[\p{L}\p{N}]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex WordRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex MultiWhitespaceRegex();
}
