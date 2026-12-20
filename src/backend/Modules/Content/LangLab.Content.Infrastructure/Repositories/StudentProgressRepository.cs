using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Progress;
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

    public async Task<IReadOnlyList<PublishedLessonMeta>> GetPublishedLessonsByLanguageAsync(
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default) =>
        await (from lesson in dbContext.Lessons.AsNoTracking()
               join module in dbContext.Modules.AsNoTracking() on lesson.ModuleId equals module.Id
               join course in dbContext.Courses.AsNoTracking() on module.CourseId equals course.Id
               where course.TargetLanguage == targetLanguage &&
                     course.Status == PublicationStatus.Published &&
                     module.Status == PublicationStatus.Published &&
                     lesson.Status == PublicationStatus.Published
               orderby course.LevelCode, course.Title, module.Position, lesson.Position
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
        .ToListAsync(cancellationToken);

    public Task<LessonProgress?> FindLessonProgressAsync(
        Guid userId,
        Guid lessonId,
        CancellationToken cancellationToken = default) =>
        dbContext.LessonProgresses
            .SingleOrDefaultAsync(p => p.UserId == userId && p.LessonId == lessonId, cancellationToken);

    public async Task<IReadOnlyList<LessonProgress>> GetUserLessonProgressesAsync(
        Guid userId,
        IReadOnlyCollection<Guid> lessonIds,
        CancellationToken cancellationToken = default)
    {
        if (lessonIds.Count == 0)
        {
            return [];
        }

        return await dbContext.LessonProgresses
            .AsNoTracking()
            .Where(p => p.UserId == userId && lessonIds.Contains(p.LessonId))
            .ToListAsync(cancellationToken);
    }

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

    public async Task<IReadOnlyList<LearningActivity>> GetActivitiesInRangeAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly fromLocalDateInclusive,
        DateOnly toLocalDateInclusive,
        CancellationToken cancellationToken = default) =>
        await dbContext.LearningActivities
            .AsNoTracking()
            .Where(a =>
                a.UserId == userId &&
                a.TargetLanguage == targetLanguage &&
                a.LocalDate >= fromLocalDateInclusive &&
                a.LocalDate <= toLocalDateInclusive)
            .OrderBy(a => a.OccurredAtUtc)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<LearningActivity>> GetRecentActivitiesAsync(
        Guid userId,
        LanguageCode targetLanguage,
        int limit,
        CancellationToken cancellationToken = default) =>
        await dbContext.LearningActivities
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.TargetLanguage == targetLanguage)
            .OrderByDescending(a => a.OccurredAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DateOnly>> GetDistinctActivityLocalDatesInRangeAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly fromLocalDateInclusive,
        DateOnly toLocalDateInclusive,
        CancellationToken cancellationToken = default) =>
        await dbContext.LearningActivities
            .AsNoTracking()
            .Where(a =>
                a.UserId == userId &&
                a.TargetLanguage == targetLanguage &&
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

    public async Task<IReadOnlyList<XpTransaction>> GetXpTransactionsInRangeAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly fromLocalDateInclusive,
        DateOnly toLocalDateInclusive,
        CancellationToken cancellationToken = default) =>
        await dbContext.XpTransactions
            .AsNoTracking()
            .Where(t =>
                t.UserId == userId &&
                t.TargetLanguage == targetLanguage &&
                t.LocalDate >= fromLocalDateInclusive &&
                t.LocalDate <= toLocalDateInclusive)
            .OrderBy(t => t.OccurredAtUtc)
            .ToListAsync(cancellationToken);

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
