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
    Task AddChunksAsync(IEnumerable<KnowledgeChunk> chunks, CancellationToken ct = default);
    Task<KnowledgeIndexStatsDto> GetStatsAsync(CancellationToken ct = default);
    Task AddWorkflowRunAsync(AgentWorkflowRun run, CancellationToken ct = default);
    Task<IReadOnlyList<AgentWorkflowRun>> GetRecentWorkflowRunsAsync(Guid userId, int limit, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

/// <summary>
/// Indexes published lesson revisions into deduplicated, language-isolated KnowledgeChunks
/// and retrieves current lessons through full-text or vector search.
/// </summary>
public sealed partial class KnowledgeRetrievalService(
    IKnowledgeRepository repository,
    IClock clock,
    IKnowledgeSearchReader searchReader,
    IKnowledgeVectorIndex? vectorIndex = null) : IKnowledgeIndexSynchronizer
{
    private const int ChunkSizeChars = 650;
    private const int ChunkOverlapChars = 100;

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
        if (useVectors && vectorIndex is not null)
        {
            var ids = await vectorIndex.SearchAsync(cleanQuery, lang, includePremium, topK, cancellationToken);
            var hits = await searchReader.ResolveAsync(ids, lang, includePremium, topK, cancellationToken);
            if (hits.Count > 0) return hits;
        }
        return await searchReader.FullTextAsync(cleanQuery, lang, includePremium, topK, cancellationToken);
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

    private static string ComputeSha256(string input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

    [GeneratedRegex(@"[\p{L}\p{N}]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex WordRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex MultiWhitespaceRegex();
}
