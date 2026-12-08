using LangLab.Ai.Contracts;
using LangLab.Content.Contracts;

namespace LangLab.Ai.Application.Retrieval;

public sealed record ReindexResult(int IndexedLessons, int IndexedChunks, int ArchivedLessons);

public sealed class KnowledgeReindexHandler(ILessonIndexSource catalog, IKnowledgeIndexSynchronizer synchronizer)
{
    public async Task<ReindexResult> HandleAsync(CancellationToken ct)
    {
        int lessons = 0, chunks = 0, archived = 0;
        await foreach (var item in catalog.ReadLessonsForIndexAsync(ct))
        {
            if (item.Published)
            {
                chunks += await synchronizer.UpsertLessonAsync(new(item.CourseId, item.LessonId, item.RevisionId,
                    item.Language, item.Locale, item.Level, item.Visibility, item.Title, item.Text), ct);
                lessons++;
            }
            else if (await synchronizer.ArchiveLessonAsync(item.LessonId, ct) > 0) archived++;
        }
        return new(lessons, chunks, archived);
    }
}
