using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class StudentProgressRepository(ContentDbContext dbContext) : IStudentProgressRepository
{
    public Task<PublishedLessonMeta?> FindPublishedLessonMetaAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default) =>
        (from lesson in dbContext.Lessons.AsNoTracking()
         join module in dbContext.Modules.AsNoTracking() on lesson.ModuleId equals module.Id
         join course in dbContext.Courses.AsNoTracking() on module.CourseId equals course.Id
         where lesson.Id == lessonId &&
               lesson.Status == PublicationStatus.Published &&
               module.Status == PublicationStatus.Published &&
               course.Status == PublicationStatus.Published
         select new PublishedLessonMeta(
             lesson.Id,
             lesson.Title,
             module.Id,
             module.Title,
             module.Position,
             lesson.Position,
             course.Id,
             course.Slug,
             course.Title,
             course.LevelCode,
             course.CoverUrl,
             course.TargetLanguage.Value,
             lesson.ContentJson, lesson.Version))
        .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ProgressLesson>> GetProgressLessonsAsync(
        Guid userId, LanguageCode language, bool includeContent, CancellationToken ct) =>
        await (from lesson in dbContext.Lessons.AsNoTracking()
               join module in dbContext.Modules on lesson.ModuleId equals module.Id
               join course in dbContext.Courses on module.CourseId equals course.Id
               join progress in dbContext.LessonProgresses.Where(p => p.UserId == userId)
                   on lesson.Id equals progress.LessonId into saved
               from progress in saved.DefaultIfEmpty()
               where course.TargetLanguage == language &&
                     course.Status == PublicationStatus.Published &&
                     module.Status == PublicationStatus.Published &&
                     lesson.Status == PublicationStatus.Published
               orderby course.LevelCode, course.Title, module.Position, lesson.Position, lesson.Id
               select new ProgressLesson(
                   new PublishedLessonMeta(lesson.Id, lesson.Title, module.Id, module.Title, module.Position,
                       lesson.Position, course.Id, course.Slug, course.Title, course.LevelCode, course.CoverUrl,
                       course.TargetLanguage.Value, includeContent ? lesson.ContentJson : null, lesson.Version),
                   progress != null && progress.IsCompleted, progress == null ? 0 : progress.ProgressPercent,
                   progress == null ? null : progress.LastSectionId, progress == null ? null : progress.UpdatedAtUtc))
        .ToListAsync(ct);

    public Task<LessonProgress?> FindLessonProgressAsync(
        Guid userId,
        Guid lessonId,
        CancellationToken cancellationToken = default) =>
        dbContext.LessonProgresses
            .SingleOrDefaultAsync(p => p.UserId == userId && p.LessonId == lessonId, cancellationToken);

    public Task AddLessonProgressAsync(
        LessonProgress progress,
        CancellationToken cancellationToken = default)
    {
        dbContext.LessonProgresses.Add(progress);
        return Task.CompletedTask;
    }

    public Task<LearningActivity?> FindActivityAsync(Guid userId, string eventId,
        CancellationToken cancellationToken = default) =>
        dbContext.LearningActivities
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.UserId == userId && a.EventId == eventId, cancellationToken);

    public Task AddActivityAsync(
        LearningActivity activity,
        CancellationToken cancellationToken = default)
    {
        dbContext.LearningActivities.Add(activity);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<ProgressDay>> GetProgressDaysAsync(
        Guid userId, LanguageCode language, DateOnly from, DateOnly to, CancellationToken ct)
    {
        // Sum both event streams by day without multiplying rows when a single activity earns several awards.
        var activity = dbContext.StudyActivities
            .Where(a => a.UserId == userId && a.TargetLanguage == language && a.LocalDate >= from && a.LocalDate <= to)
            .Select(a => new
            {
                a.LocalDate, Seconds = a.DurationSec, Completed = a.Kind == LearningActivityKind.LessonCompleted ? 1 : 0,
                Active = 1, Earned = 0, Bonus = 0
            });
        var xp = dbContext.XpTransactions
            .Where(t => t.UserId == userId && t.TargetLanguage == language && t.LocalDate >= from && t.LocalDate <= to)
            .Select(t => new
            {
                t.LocalDate, Seconds = 0, Completed = 0, Active = 0,
                Earned = t.EventType == XpEventType.DailyGoalMet ? 0 : t.Delta,
                Bonus = t.EventType == XpEventType.DailyGoalMet ? t.Delta : 0
            });
        return await activity.Concat(xp)
            .GroupBy(item => item.LocalDate)
            .Select(day => new ProgressDay(day.Key, day.Sum(e => e.Seconds), day.Sum(e => e.Completed),
                day.Max(e => e.Active) > 0, new DailyXp(day.Sum(e => e.Earned), day.Sum(e => e.Bonus))))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LearningActivity>> GetRecentActivitiesAsync(
        Guid userId,
        LanguageCode targetLanguage,
        int limit,
        CancellationToken cancellationToken = default) =>
        await dbContext.StudyActivities
            .Where(a => a.UserId == userId && a.TargetLanguage == targetLanguage)
            .OrderByDescending(a => a.OccurredAtUtc)
            .ThenByDescending(a => a.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DateOnly>> GetDistinctActivityLocalDatesInRangeAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly fromLocalDateInclusive,
        DateOnly toLocalDateInclusive,
        CancellationToken cancellationToken = default) =>
        await dbContext.StudyActivities
            .Where(a =>
                a.UserId == userId &&
                a.TargetLanguage == targetLanguage &&
                a.Kind != LearningActivityKind.ProgressSaved &&
                a.LocalDate >= fromLocalDateInclusive &&
                a.LocalDate <= toLocalDateInclusive)
            .Select(a => a.LocalDate)
            .Distinct()
            .ToListAsync(cancellationToken);

    public Task<int?> GetAwardedXpAsync(
        Guid userId,
        string eventKey,
        CancellationToken cancellationToken = default) =>
        dbContext.XpTransactions
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.EventKey == eventKey)
            .Select(t => (int?)t.Delta).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlySet<string>> GetExistingXpEventKeysAsync(
        Guid userId,
        IReadOnlyCollection<string> eventKeys,
        CancellationToken cancellationToken = default)
    {
        if (eventKeys.Count == 0)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }

        var existing = await dbContext.XpTransactions
            .AsNoTracking()
            .Where(t => t.UserId == userId && eventKeys.Contains(t.EventKey))
            .Select(t => t.EventKey)
            .ToListAsync(cancellationToken);

        return new HashSet<string>(existing, StringComparer.Ordinal);
    }

    public async Task<DailyXp> GetDailyXpAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly localDate,
        CancellationToken cancellationToken = default) =>
        await dbContext.XpTransactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.TargetLanguage == targetLanguage && t.LocalDate == localDate)
            .GroupBy(t => t.LocalDate)
            .Select(day => new DailyXp(
                day.Sum(t => t.EventType != XpEventType.DailyGoalMet ? t.Delta : 0),
                day.Sum(t => t.EventType == XpEventType.DailyGoalMet ? t.Delta : 0)))
            .SingleOrDefaultAsync(cancellationToken) ?? new DailyXp(0, 0);

    public Task AddXpTransactionAsync(
        XpTransaction transaction,
        CancellationToken cancellationToken = default)
    {
        dbContext.XpTransactions.Add(transaction);
        return Task.CompletedTask;
    }

    public Task<int> GetCompletedLessonsCountForLanguageAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default) =>
        (from progress in dbContext.LessonProgresses.AsNoTracking()
         join lesson in dbContext.Lessons.AsNoTracking() on progress.LessonId equals lesson.Id
         join module in dbContext.Modules.AsNoTracking() on lesson.ModuleId equals module.Id
         join course in dbContext.Courses.AsNoTracking() on module.CourseId equals course.Id
         where progress.UserId == userId &&
               progress.IsCompleted &&
               course.TargetLanguage == targetLanguage &&
               course.Status == PublicationStatus.Published &&
               module.Status == PublicationStatus.Published &&
               lesson.Status == PublicationStatus.Published
         select progress.LessonId)
        .CountAsync(cancellationToken);

    public Task<UserLanguageStats?> FindUserLanguageStatsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default) =>
        dbContext.UserLanguageStats
            .SingleOrDefaultAsync(s => s.UserId == userId && s.TargetLanguage == targetLanguage, cancellationToken);

    public Task AddUserLanguageStatsAsync(
        UserLanguageStats stats,
        CancellationToken cancellationToken = default)
    {
        dbContext.UserLanguageStats.Add(stats);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);

    public Task<bool> TrySaveProgressAsync(CancellationToken ct) => dbContext.TrySaveProgressAsync(ct);
}
