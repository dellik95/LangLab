using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Progress;
using LangLab.Identity.Contracts;
using LangLab.Content.Application.Offline;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Offline;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Offline;

public sealed class EfOfflineSyncRepository(ContentDbContext db, LessonProgressWriter writer, IUserLearningContextReader contextReader) : IOfflineSyncRepository
{
    public async Task<OfflineCourseSourceData?> LoadCourseForManifestAsync(Guid courseId, CancellationToken ct)
    {
        var course = await db.Courses
            .AsNoTracking()
            .Include(c => c.Modules)
                .ThenInclude(m => m.Lessons)
            .FirstOrDefaultAsync(c => c.Id == courseId, ct);

        if (course is null) return null;

        var lessonIds = course.Modules.SelectMany(m => m.Lessons).Select(l => l.Id).ToList();
        var latestRevisions = await db.LessonRevisions
            .AsNoTracking()
            .Where(r => lessonIds.Contains(r.LessonId))
            .GroupBy(r => r.LessonId)
            .Select(g => new { LessonId = g.Key, MaxRev = g.Max(r => r.RevisionNumber) })
            .ToDictionaryAsync(x => x.LessonId, x => x.MaxRev, ct);

        var lessons = course.Modules
            .Where(m => course.Status == PublicationStatus.Published && m.Status == PublicationStatus.Published)
            .OrderBy(m => m.Position)
            .ThenBy(m => m.Id)
            .SelectMany(m => m.Lessons
                .Where(l => l.Status == PublicationStatus.Published)
                .OrderBy(l => l.Position)
                .ThenBy(l => l.Id)
                .Select(l => new OfflineLessonPackageDto(
                    l.Id,
                    m.Id,
                    m.Title,
                    m.Position,
                    l.Position,
                    l.Slug,
                    l.Title,
                    l.Summary,
                    l.TheoryText,
                    l.ExamplesText,
                    l.ContentJson,
                    latestRevisions.GetValueOrDefault(l.Id, 1))))
            .ToList();

        return new OfflineCourseSourceData(
            course.Id,
            course.Slug,
            course.Title,
            course.TargetLanguage.Value,
            course.LevelCode,
            course.Status == PublicationStatus.Published,
            lessons,
            course.Summary,
            course.CoverUrl,
            course.InstructionLocale,
            course.LevelScale,
            course.Program);
    }

    public async Task<IReadOnlyDictionary<Guid, Guid>> LoadTrainerGenerationsAsync(Guid userId, Guid[] lessonIds, CancellationToken ct) =>
        await db.LessonProgresses.AsNoTracking()
            .Where(x => x.UserId == userId && lessonIds.Contains(x.LessonId) && x.TrainerGeneration != Guid.Empty)
            .ToDictionaryAsync(x => x.LessonId, x => x.TrainerGeneration, ct);

    public Task<OfflineSyncEvent?> FindSyncEventAsync(Guid userId, string clientEventId, CancellationToken ct) =>
        db.OfflineSyncEvents.FirstOrDefaultAsync(e => e.UserId == userId && e.ClientEventId == clientEventId, ct);

    public async Task<OfflineLessonCheckInfo?> GetLessonCheckInfoAsync(Guid lessonId, CancellationToken ct)
    {
        var row = await (
            from l in db.Lessons.AsNoTracking()
            join m in db.Modules.AsNoTracking() on l.ModuleId equals m.Id
            join c in db.Courses.AsNoTracking() on m.CourseId equals c.Id
            where l.Id == lessonId
            select new
            {
                l.Id,
                CourseId = c.Id,
                c.LevelCode,
                LessonPublished = l.Status == PublicationStatus.Published && m.Status == PublicationStatus.Published
                    && c.Status == PublicationStatus.Published
            }).FirstOrDefaultAsync(ct);

        if (row is null) return null;

        var rev = await db.LessonRevisions
            .AsNoTracking()
            .Where(r => r.LessonId == lessonId)
            .MaxAsync(r => (int?)r.RevisionNumber, ct) ?? 1;

        return new OfflineLessonCheckInfo(row.Id, row.CourseId, row.LevelCode, row.LessonPublished, rev);
    }

    public async Task<DomainFailure?> StageProgressAsync(Guid userId, OfflineSyncActionItem action, CancellationToken ct)
    {
        var context = await contextReader.GetAsync(userId, null, ct);
        var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyMinutes);
        var change = new LessonChange(action.LessonId, action.ProgressPercent, action.IsCompleted,
            action.ActiveDurationSec, action.LastSectionId, action.StateJson, action.ClientEventId,
            action.ResetTrainer, action.OccurredAtUtc, action.ExpectedGeneration);
        var outcome = await writer.StageAsync(userId, change, prefs, ct, offline: true);
        return outcome.Value is DomainFailure error ? error : (DomainFailure?)null;
    }

    public Task AddSyncEventAsync(OfflineSyncEvent syncEvent, CancellationToken ct) =>
        db.OfflineSyncEvents.AddAsync(syncEvent, ct).AsTask();

    public Task<bool> TrySaveAsync(CancellationToken ct) => db.TrySaveProgressAsync(ct);
}
