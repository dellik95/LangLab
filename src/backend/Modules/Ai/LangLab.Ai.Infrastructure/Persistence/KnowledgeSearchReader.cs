using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class KnowledgeSearchReader(AiDbContext db) : IKnowledgeSearchReader
{
    public async Task<IReadOnlyList<KnowledgeSearchHitDto>> FullTextAsync(string query, string language, bool premium, int limit, CancellationToken ct)
    {
        var indexed = await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS [Value] FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID('ai.KnowledgeChunks')
            """).SingleAsync(ct);
        List<RankedChunk> ranked;
        if (indexed > 0)
        {
            ranked = await db.Database.SqlQuery<RankedChunk>($"""
                SELECT TOP ({limit}) c.Id, ft.[RANK] AS Score
                FROM FREETEXTTABLE(ai.KnowledgeChunks, (Title, ContentText), {query}) ft
                JOIN ai.KnowledgeChunks c ON c.Id = ft.[KEY]
                WHERE c.IsActive = 1 AND c.TargetLanguage = {language} AND ({premium} = 1 OR c.Visibility = 'Public')
                ORDER BY ft.[RANK] DESC, c.Id
                """).ToListAsync(ct);
        }
        else
        {
            // SQL Server editions without the optional full-text engine use the persisted word tokens.
            var words = Regex.Matches(query.ToLowerInvariant(), @"[\p{L}\p{N}]{2,}")
                .Select(m => m.Value).Distinct().Take(100);
            var tokens = JsonSerializer.Serialize(words);
            ranked = await db.Database.SqlQuery<RankedChunk>($"""
                SELECT TOP ({limit}) c.Id, COUNT(*) AS Score
                FROM ai.KnowledgeChunks c CROSS APPLY OPENJSON(c.TokensJson) t
                JOIN OPENJSON({tokens}) q ON t.value = q.value
                WHERE c.IsActive = 1 AND c.TargetLanguage = {language} AND ({premium} = 1 OR c.Visibility = 'Public')
                GROUP BY c.Id ORDER BY COUNT(*) DESC, c.Id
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
            c.IsActive && c.TargetLanguage == language && (premium || c.Visibility == "Public")).ToDictionaryAsync(c => c.Id, ct);
        return rankedIds.Where(chunks.ContainsKey).Take(limit).Select((id, rank) =>
        {
            var c = chunks[id];
            return new KnowledgeSearchHitDto(c.Id, c.CourseId, c.LessonId, c.RevisionId, c.TargetLanguage,
                c.LevelCode, c.Title, c.ContentText.Length > 260 ? c.ContentText[..260] + "..." : c.ContentText, 1d / (rank + 1));
        }).ToArray();
    }

    private sealed record RankedChunk(Guid Id, int Score);
}
