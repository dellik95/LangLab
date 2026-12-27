using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Contracts;
using LangLab.Knowledge.Application.Features.Retrieval;
using LangLab.Knowledge.Contracts;
using LangLab.Knowledge.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Knowledge.Infrastructure.Persistence;

public sealed partial class KnowledgeSearchReader(KnowledgeDbContext db, ILessonIndexSource catalog, ITokenCounter? tokenCounter = null) : IKnowledgeSearchReader
{
    private const int MaxQueryWords = 100;
    private const int PreviewLength = 260;
    private const string PublicVisibility = "Public";
    private readonly KnowledgeChunker chunker = new(tokenCounter);

    [GeneratedRegex("<[^>]+>", RegexOptions.Compiled)]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex MultiWhitespaceRegex();

    private static string BuildPlainTextPreview(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var withoutTags = HtmlTagRegex().Replace(raw, " ");
        var decoded = WebUtility.HtmlDecode(withoutTags);
        var normalized = MultiWhitespaceRegex().Replace(decoded, " ").Trim();
        return normalized.Length > PreviewLength ? normalized[..PreviewLength] + "..." : normalized;
    }

    public async Task<IReadOnlyList<KnowledgeSearchHitDto>> FullTextAsync(string query, string language, bool premium, int limit, CancellationToken ct)
    {
        var indexed = await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID('knowledge.KnowledgeChunks')
            """).SingleAsync(ct);
        List<RankedChunk> ranked;
        if (indexed > 0)
        {
            ranked = await db.Database.SqlQuery<RankedChunk>($"""
                WITH candidates AS (
                SELECT c.Id, ft.[RANK] AS Score,
                    ROW_NUMBER() OVER (PARTITION BY c.LessonId ORDER BY ft.[RANK] DESC, c.Id) AS Position
                FROM FREETEXTTABLE(knowledge.KnowledgeChunks, (Title, ContentText), {query}) ft
                JOIN knowledge.KnowledgeChunks c ON c.Id = ft.[KEY]
                WHERE c.IsActive = 1 AND c.TargetLanguage = {language} AND ({premium} = 1 OR c.Visibility = {PublicVisibility})
                )
                SELECT TOP ({limit}) Id, Score FROM candidates WHERE Position = 1 ORDER BY Score DESC, Id
                """).ToListAsync(ct);
        }
        else
        {
            // SQL Server editions without the optional full-text engine use the persisted word tokens.
            var words = Regex.Matches(query.ToLowerInvariant(), @"[\p{L}\p{N}]{2,}")
                .Select(m => m.Value).Distinct().Take(MaxQueryWords);
            var tokens = JsonSerializer.Serialize(words);
            // Count each query term once per lesson, then cite the passage with the strongest overlap.
            ranked = await db.Database.SqlQuery<RankedChunk>($"""
                WITH matches AS (
                SELECT c.Id, c.LessonId, q.value AS Token,
                    ROW_NUMBER() OVER (PARTITION BY c.LessonId, q.value ORDER BY c.Id) AS Occurrence
                FROM knowledge.KnowledgeChunks c CROSS APPLY OPENJSON(c.TokensJson) t
                JOIN OPENJSON({tokens}) q ON t.value = q.value
                WHERE c.IsActive = 1 AND c.TargetLanguage = {language} AND ({premium} = 1 OR c.Visibility = {PublicVisibility})
                ), chunks AS (
                SELECT Id, LessonId, COUNT(DISTINCT Token) AS MatchingTerms, COUNT(*) AS Frequency,
                    SUM(CASE WHEN Occurrence = 1 THEN 1 ELSE 0 END) AS NewTerms
                FROM matches GROUP BY Id, LessonId
                ), candidates AS (
                SELECT Id, MatchingTerms, Frequency, SUM(NewTerms) OVER (PARTITION BY LessonId) AS Score,
                    ROW_NUMBER() OVER (PARTITION BY LessonId ORDER BY MatchingTerms DESC, Frequency DESC, Id) AS Position
                FROM chunks
                )
                SELECT TOP ({limit}) Id, Score FROM candidates WHERE Position = 1
                ORDER BY Score DESC, MatchingTerms DESC, Frequency DESC, Id
                """).ToListAsync(ct);
        }
        var scores = ranked.ToDictionary(r => r.Id, r => r.Score);
        var hits = await ResolveAsync(ranked.Select(r => r.Id).ToArray(), language, premium, limit, ct);
        return hits.Select(h => h with { Score = scores[h.ChunkId] }).ToArray();
    }

    public async Task<IReadOnlyList<KnowledgeSearchHitDto>> ResolveAsync(IReadOnlyList<Guid> rankedIds, string language, bool premium, int limit, CancellationToken ct)
    {
        if (rankedIds.Count == 0) return [];
        var chunks = await db.KnowledgeChunks.AsNoTracking().Where(c => rankedIds.Contains(c.Id) &&
            c.IsActive && c.TargetLanguage == language && (premium || c.Visibility == PublicVisibility)).ToDictionaryAsync(c => c.Id, ct);
        // Full text and vector results are candidates. Revalidate only these lessons against
        // Content, including edits that did not create a new revision, before returning text.
        if (chunks.Count == 0) return [];
        var candidates = chunks.Values.ToLookup(c => c.LessonId);
        var allowed = new HashSet<Guid>();
        await foreach (var lesson in catalog.ReadCandidateLessonsAsync(candidates.Select(g => g.Key).ToArray(), ct))
        {
            if (!lesson.Published || lesson.Language != language || !premium && lesson.Visibility != PublicVisibility) continue;
            var document = KnowledgeDocument.From(lesson);
            var hashes = document.Hashes(chunker.SplitIntoChunks(lesson.Text));
            foreach (var chunk in candidates[lesson.LessonId])
            {
                if (document.MatchesMetadata(chunk) && document.MatchesText(chunk, hashes))
                    allowed.Add(chunk.Id);
            }
        }

        return rankedIds.Where(allowed.Contains).Distinct().Take(limit).Select((id, rank) =>
        {
            var c = chunks[id];
            return new KnowledgeSearchHitDto(c.Id, c.CourseId, c.LessonId, c.RevisionId, c.TargetLanguage,
                c.LevelCode, c.Title, BuildPlainTextPreview(c.ContentText), 1d / (rank + 1));
        }).ToArray();
    }

    private sealed record RankedChunk(Guid Id, int Score);
}
