using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Vocabulary.LearningPaths;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class LearningPathRepository(ContentDbContext dbContext) : ILearningPathRepository
{
    public Task<Course?> FindPublishedCourseAsync(
        Guid courseId,
        CancellationToken cancellationToken = default) =>
        dbContext.Courses
            .AsNoTracking()
            .Where(c => c.Id == courseId && c.Status == PublicationStatus.Published)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<PathCourse>> GetPublishedPathsAsync(
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default) =>
        await dbContext.Courses
            .AsNoTracking()
            .Where(c => c.TargetLanguage == targetLanguage && c.Status == PublicationStatus.Published)
            .OrderBy(c => c.LevelCode)
            .ThenBy(c => c.Title).ThenBy(c => c.Id)
            .Select(c => new PathCourse(c.Id, c.Slug, c.Title, c.Summary, c.LevelCode,
                c.Modules.Where(m => m.Status == PublicationStatus.Published)
                    .OrderBy(m => m.Position).ThenBy(m => m.Id)
                    .Select(m => new PathModule(m.Id, m.Title, m.Summary, m.Position,
                        m.Lessons.Where(l => l.Status == PublicationStatus.Published)
                            .OrderBy(l => l.Position).ThenBy(l => l.Id)
                            .Select(l => new PathLesson(l.Id, l.Slug, l.Title, l.Summary, l.Position)).ToList())).ToList()))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CourseEnrollment>> GetUserEnrollmentsAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await dbContext.CourseEnrollments
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.StartedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<CourseEnrollment?> FindEnrollmentAsync(
        Guid userId,
        Guid courseId,
        CancellationToken cancellationToken = default) =>
        dbContext.CourseEnrollments
            .SingleOrDefaultAsync(e => e.UserId == userId && e.CourseId == courseId, cancellationToken);

    public Task AddEnrollmentAsync(CourseEnrollment enrollment, CancellationToken cancellationToken = default)
    {
        dbContext.CourseEnrollments.Add(enrollment);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<PathProgress>> GetUserLessonProgressesAsync(
        Guid userId,
        IReadOnlyCollection<Guid> lessonIds,
        CancellationToken cancellationToken = default)
    {
        if (lessonIds.Count == 0) return [];
        return await dbContext.LessonProgresses
            .AsNoTracking()
            .Where(p => p.UserId == userId && lessonIds.Contains(p.LessonId))
            .Select(p => new PathProgress(p.LessonId, p.IsCompleted, p.ProgressPercent))
            .ToListAsync(cancellationToken);
    }

    public Task<bool> IsPublishedLessonAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
        (from l in dbContext.Lessons.AsNoTracking()
         join m in dbContext.Modules.AsNoTracking() on l.ModuleId equals m.Id
         join c in dbContext.Courses.AsNoTracking() on m.CourseId equals c.Id
         where l.Id == lessonId &&
               l.Status == PublicationStatus.Published &&
               m.Status == PublicationStatus.Published &&
               c.Status == PublicationStatus.Published
         select l.Id).AnyAsync(cancellationToken);

    public Task<IReadOnlyList<(LessonLexeme Link, Lexeme Lexeme)>> GetLessonLexemesAsync(
        Guid lessonId,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.GetLessonLexemesAsync(dbContext, lessonId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> GetLexemeCountsByLessonIdsAsync(
        IReadOnlyCollection<Guid> lessonIds,
        CancellationToken cancellationToken = default)
    {
        if (lessonIds.Count == 0) return new Dictionary<Guid, int>();

        return await dbContext.LessonLexemes
            .AsNoTracking()
            .Where(ll => lessonIds.Contains(ll.LessonId))
            .GroupBy(ll => ll.LessonId)
            .Select(g => new { LessonId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.LessonId, x => x.Count, cancellationToken);
    }

    public Task<IReadOnlyList<UserWord>> GetUserWordsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        string locale,
        CancellationToken cancellationToken = default) =>
        VocabularyQueries.GetUserWordsAsync(dbContext, userId, targetLanguage, locale, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
