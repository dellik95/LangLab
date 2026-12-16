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
    private const int InitialRevision = 1;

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
                    latestRevisions.GetValueOrDefault(l.Id, InitialRevision))))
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

    public async Task<IReadOnlyList<OfflineSyncEvent>> LoadSyncEventsAsync(
        Guid userId, string[] eventIds, CancellationToken ct) =>
        await db.OfflineSyncEvents.AsNoTracking()
            .Where(e => e.UserId == userId && eventIds.Contains(e.ClientEventId))
            .ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, OfflineLessonCheckInfo>> LoadLessonChecksAsync(
        Guid[] lessonIds, CancellationToken ct) =>
        await (from lesson in db.Lessons.AsNoTracking()
               join module in db.Modules on lesson.ModuleId equals module.Id
               join course in db.Courses on module.CourseId equals course.Id
               where lessonIds.Contains(lesson.Id)
               select new OfflineLessonCheckInfo(
                   lesson.Id, course.Id, course.LevelCode,
                   lesson.Status == PublicationStatus.Published &&
                   module.Status == PublicationStatus.Published &&
                   course.Status == PublicationStatus.Published,
                   db.LessonRevisions.Where(r => r.LessonId == lesson.Id)
                       .Max(r => (int?)r.RevisionNumber) ?? InitialRevision))
            .ToDictionaryAsync(x => x.LessonId, ct);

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
