using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Knowledge.Contracts;

namespace LangLab.Knowledge.Application.Features.Retrieval;

/// <summary>
/// Indexes published lesson revisions into deduplicated, boundary-aware, language-isolated KnowledgeChunks
/// and retrieves grounded lessons through Hybrid Search (VectorStore + Full-Text with Reciprocal Rank Fusion).
/// </summary>
public sealed class KnowledgeRetrievalService(
    IKnowledgeRepository repository,
    IClock clock,
    IKnowledgeSearchReader searchReader,
    IKnowledgeVectorIndex? vectorIndex = null,
    ITokenCounter? tokenCounter = null) : IKnowledgeIndexSynchronizer, IKnowledgeRetriever
{
    private readonly KnowledgeRevisionWriter writer = new(repository, clock, vectorIndex, tokenCounter);
    private const double RrfK = 60.0;

    public Task<int> UpsertLessonAsync(KnowledgeIndexDocument document, CancellationToken cancellationToken = default) =>
        writer.UpsertLessonAsync(document, cancellationToken);

    public Task<int> ArchiveLessonAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
        writer.ArchiveLessonAsync(lessonId, cancellationToken);

    public async Task<IReadOnlyList<KnowledgeSearchHitDto>> SearchAsync(
        string query,
        string targetLanguage,
        bool includePremium,
        int topK = 5,
        CancellationToken cancellationToken = default,
        bool useVectors = false,
        bool requireEvidence = false)
    {
        var cleanQuery = (query ?? string.Empty).Trim();
        if (cleanQuery.Length is < 2 or > 4000)
        {
            return [];
        }

        var lang = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant();
        topK = Math.Clamp(topK, 1, 12);

        var candidateLimit = Math.Min(20, topK * 2);
        var lexicalHits = await searchReader.FullTextAsync(cleanQuery, lang, includePremium, candidateLimit, cancellationToken);
        // Nearest neighbours exist even for unrelated topics. Workflow citations require independent text evidence.
        if (requireEvidence && lexicalHits.Count == 0) return [];

        IReadOnlyList<KnowledgeSearchHitDto> vectorHits = [];
        if (useVectors && vectorIndex is not null)
        {
            var ids = await vectorIndex.SearchAsync(cleanQuery, lang, includePremium, candidateLimit, cancellationToken);
            if (ids.Count > 0)
            {
                vectorHits = await searchReader.ResolveAsync(ids, lang, includePremium, candidateLimit, cancellationToken);
            }
        }

        if (requireEvidence)
        {
            var supported = lexicalHits.Select(h => h.LessonId).ToHashSet();
            vectorHits = vectorHits.Where(h => supported.Contains(h.LessonId)).ToArray();
        }
        var semantic = vectorHits.DistinctBy(h => h.LessonId).ToArray();
        var lexical = lexicalHits.DistinctBy(h => h.LessonId).ToArray();
        if (semantic.Length == 0) return lexical.Take(topK).ToArray();
        if (lexical.Length == 0) return semantic.Take(topK).ToArray();
        return FuseWithReciprocalRank(semantic, lexical, topK);
    }

    public Task<KnowledgeIndexStatsDto> GetStatsAsync(CancellationToken ct = default) => repository.GetStatsAsync(ct);

    /// <summary>
    /// Combines semantic vector hits and lexical full-text hits using Reciprocal Rank Fusion (RRF),
    /// preserving one citation per lesson and boosting chunks found by both retrievers.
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
            items[hit.LessonId] = hit;
            scores[hit.LessonId] = scores.GetValueOrDefault(hit.LessonId) + (1.0 / (RrfK + i + 1));
        }

        for (var i = 0; i < lexicalHits.Count; i++)
        {
            var hit = lexicalHits[i];
            items[hit.LessonId] = hit; // Cite the excerpt containing the query terms.
            scores[hit.LessonId] = scores.GetValueOrDefault(hit.LessonId) + (1.0 / (RrfK + i + 1));
        }

        return scores
            .OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key)
            .Take(topK)
            .Select(kv => items[kv.Key] with { Score = Math.Round(kv.Value, 6) })
            .ToArray();
    }
}
