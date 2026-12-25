using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Knowledge.Domain.Entities;
using LangLab.Content.Contracts;

namespace LangLab.Knowledge.Application.Features.Retrieval;

public sealed class KnowledgeCoverage(string language, string level)
{
    public string Language { get; } = language;
    public string Level { get; } = level;
    public int Published { get; internal set; }
    public int Indexed { get; internal set; }
    public int Chunks { get; internal set; }
    public int Missing { get; internal set; }
    public int Stale { get; internal set; }
    public int MetadataMismatch { get; internal set; }
    public int Duplicates { get; internal set; }
    public int Extra { get; internal set; }
}

internal sealed record CatalogScanResult(IReadOnlyList<KnowledgeCoverage> Coverage, List<Guid> Changes,
    int CurrentLessons, int CurrentChunks);

public sealed class KnowledgeCatalogScan(ILessonIndexSource catalog, IKnowledgeRepository repository,
    ITokenCounter? tokenCounter = null)
{
    private const int LessonsPerPage = 64;
    private readonly KnowledgeChunker chunker = new(tokenCounter);

    internal async Task<CatalogScanResult> ReadAsync(CancellationToken ct)
    {
        var groups = new Dictionary<(string Language, string Level), KnowledgeCoverage>();
        KnowledgeCoverage Group(string language, string level)
        {
            if (!groups.TryGetValue((language, level), out var group))
                groups[(language, level)] = group = new(language, level);
            return group;
        }

        var extra = await repository.ActiveLessonIdsAsync(ct);
        var changes = new List<Guid>();
        int currentLessons = 0, currentChunks = 0;
        var published = catalog.ReadLessonsForIndexAsync(ct).Where(l => l.Published);
        await foreach (var page in published.Chunk(LessonsPerPage).WithCancellation(ct))
        {
            var active = await repository.ReadActiveAsync(page.Select(l => l.LessonId).ToArray(), ct);
            var byLesson = active.ToLookup(c => c.LessonId);
            foreach (var lesson in page)
            {
                ct.ThrowIfCancellationRequested();
                extra.Remove(lesson.LessonId);
                var group = Group(lesson.Language, lesson.Level);
                group.Published++;
                var chunks = byLesson[lesson.LessonId].ToArray();
                if (chunks.Length == 0)
                {
                    group.Missing++;
                    changes.Add(lesson.LessonId);
                    continue;
                }

                group.Indexed++;
                group.Chunks += chunks.Length;
                var document = KnowledgeDocument.From(lesson);
                var hashes = document.Hashes(chunker.SplitIntoChunks(lesson.Text));
                if (!document.Complete(chunks, hashes))
                {
                    group.Stale++;
                    if (chunks.Any(c => !document.MatchesMetadata(c))) group.MetadataMismatch++;
                    group.Duplicates += Duplicates(chunks);
                    changes.Add(lesson.LessonId);
                    continue;
                }
                currentLessons++;
                currentChunks += chunks.Length;
            }
        }

        // Only a completed scan proves absence. No mutation takes place while reading a page.
        foreach (var ids in extra.Chunk(LessonsPerPage))
        {
            foreach (var chunks in (await repository.ReadActiveAsync(ids, ct)).GroupBy(c => c.LessonId))
            {
                var first = chunks.First();
                var group = Group(first.TargetLanguage, first.LevelCode);
                group.Extra++;
                group.Duplicates += Duplicates(chunks);
                changes.Add(chunks.Key);
            }
        }

        return new(groups.Values.OrderBy(x => x.Language).ThenBy(x => x.Level).ToArray(),
            changes, currentLessons, currentChunks);
    }

    private static int Duplicates(IEnumerable<KnowledgeChunk> chunks) =>
        chunks.GroupBy(c => c.TextHash).Sum(g => g.Count() - 1);
}
