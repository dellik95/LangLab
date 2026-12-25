using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Content.Application.Features.Learning.Offline;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Offline;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Offline;

public sealed class OfflineSyncRepository(ContentDbContext db, LessonProgressWriter writer) : IOfflineSyncRepository
{
    private const int InitialRevision = 1;

    public Task<OfflineCourseSourceData?> LoadCourseForManifestAsync(Guid courseId, CancellationToken ct) =>
        db.Courses.AsNoTracking()
            .Where(course => course.Id == courseId && course.Status == PublicationStatus.Published)
            .Select(course => new OfflineCourseSourceData(
                course.Id, course.Slug, course.Title, course.TargetLanguage.Value, course.LevelCode, true,
                (from module in course.Modules
                 where module.Status == PublicationStatus.Published
                 from lesson in module.Lessons
                 where lesson.Status == PublicationStatus.Published
                 orderby module.Position, module.Id, lesson.Position, lesson.Id
                 select new OfflineLessonPackageDto(
                     lesson.Id, module.Id, module.Title, module.Position, lesson.Position, lesson.Slug,
                     lesson.Title, lesson.Summary, lesson.TheoryText, lesson.ExamplesText, lesson.ContentJson,
                     db.LessonRevisions.Where(r => r.LessonId == lesson.Id)
                         .Max(r => (int?)r.RevisionNumber) ?? InitialRevision, lesson.Version)).ToArray(),
                course.Summary, course.CoverUrl, course.InstructionLocale, course.LevelScale, course.Program))
            .SingleOrDefaultAsync(ct);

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
                       .Max(r => (int?)r.RevisionNumber) ?? InitialRevision, lesson.Version))
            .ToDictionaryAsync(x => x.LessonId, ct);

    public async Task<DomainFailure?> StageProgressAsync(Guid userId, OfflineSyncActionItem action, CancellationToken ct)
    {
        var change = new LessonChange(action.LessonId, action.ProgressPercent, action.IsCompleted,
            action.ActiveDurationSec, action.LastSectionId, action.StateJson, action.ClientEventId,
            action.ResetTrainer, action.OccurredAtUtc, action.ExpectedGeneration, action.ExpectedLessonVersion);
        var outcome = await writer.StageAsync(userId, change, ct);
        return outcome.Value is DomainFailure error ? error : (DomainFailure?)null;
    }

    public Task AddSyncEventAsync(OfflineSyncEvent syncEvent, CancellationToken ct) =>
        db.OfflineSyncEvents.AddAsync(syncEvent, ct).AsTask();

    public Task<bool> TrySaveAsync(CancellationToken ct) => db.TrySaveProgressAsync(ct);
}
