using LangLab.Ai.Contracts;
using LangLab.Content.Contracts;

namespace LangLab.Ai.Application.Retrieval;

public sealed class KnowledgeReindexHandler(ILessonIndexSource catalog, IKnowledgeIndexSynchronizer synchronizer, IKnowledgeRepository repository)
{
    public async Task<ReindexResult> HandleAsync(CancellationToken ct)
    {
        int lessons = 0, chunks = 0, archived = 0;
        var missing = await repository.ActiveLessonIdsAsync(ct);
        await foreach (var item in catalog.ReadLessonsForIndexAsync(ct))
        {
            missing.Remove(item.LessonId);
            if (item.Published)
            {
                chunks += await synchronizer.UpsertLessonAsync(new(item.CourseId, item.LessonId, item.RevisionId,
                    item.Language, item.Locale, item.Level, item.Visibility, item.Title, item.Text), ct);
                lessons++;
            }
            else if (await synchronizer.ArchiveLessonAsync(item.LessonId, ct) > 0) archived++;
        }
        // Only a completed scan proves absence. Never sweep after a cancellation or a failed page.
        foreach (var lessonId in missing)
        {
            ct.ThrowIfCancellationRequested();
            if (await synchronizer.ArchiveLessonAsync(lessonId, ct) > 0) archived++;
        }
        return new(lessons, chunks, archived);
    }
}
