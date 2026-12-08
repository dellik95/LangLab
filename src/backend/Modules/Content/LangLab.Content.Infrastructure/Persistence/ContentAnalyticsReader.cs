using LangLab.Content.Contracts;
using Microsoft.EntityFrameworkCore;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Enums;
namespace LangLab.Content.Infrastructure.Persistence;

public sealed class ContentAnalyticsReader(ContentDbContext contentDb) : IContentAnalyticsReader
{
    public async Task<LearningAnalytics> ReadAsync(DateTimeOffset currentStartOffset, DateTimeOffset prevStartOffset, LanguageCode? langCodeFilter, CancellationToken cancellationToken)
    {
        var activitiesBase = contentDb.LearningActivities.AsNoTracking().AsQueryable();
        if (langCodeFilter.HasValue)
        {
            activitiesBase = activitiesBase.Where(a => a.TargetLanguage == langCodeFilter.Value);
        }

        var currentActivities = await activitiesBase
            .Where(a => a.OccurredAtUtc >= currentStartOffset)
            .Select(a => new { a.UserId, a.OccurredAtUtc, a.Kind })
            .ToListAsync(cancellationToken);

        var prevActiveLearners = await activitiesBase
            .Where(a => a.OccurredAtUtc >= prevStartOffset && a.OccurredAtUtc < currentStartOffset)
            .Select(a => a.UserId)
            .Distinct()
            .CountAsync(cancellationToken);

        var currentActiveLearners = currentActivities.Select(a => a.UserId).Distinct().Count();
        var completedLessonsCurrent = currentActivities.Count(a => a.Kind == LearningActivityKind.LessonCompleted);
        var completedLessonsPrev = await activitiesBase
            .CountAsync(a => a.OccurredAtUtc >= prevStartOffset && a.OccurredAtUtc < currentStartOffset && a.Kind == LearningActivityKind.LessonCompleted, cancellationToken);

        var sessionsBase = contentDb.ExerciseSessions.AsNoTracking().Where(s => s.Status == ExerciseSessionStatus.Completed);
        if (langCodeFilter.HasValue)
        {
            sessionsBase = sessionsBase.Where(s => s.TargetLanguage == langCodeFilter.Value);
        }

        var currentSessions = await sessionsBase
            .Where(s => s.CompletedAtUtc >= currentStartOffset)
            .Select(s => new { s.CompletedAtUtc, s.ScorePercent })
            .ToListAsync(cancellationToken);

        var prevPracticeCount = await sessionsBase
            .CountAsync(s => s.CompletedAtUtc >= prevStartOffset && s.CompletedAtUtc < currentStartOffset, cancellationToken);

        var avgPracticeScore = currentSessions.Count == 0
            ? 0.0
            : Math.Round(currentSessions.Average(s => s.ScorePercent), 1);

        var coursesQuery = contentDb.Courses
            .AsNoTracking()
            .Where(c => c.Status == PublicationStatus.Published);

        if (langCodeFilter.HasValue)
        {
            coursesQuery = coursesQuery.Where(c => c.TargetLanguage == langCodeFilter.Value);
        }

        var courses = await coursesQuery
            .Select(c => new
            {
                c.Id,
                c.Slug,
                c.Title,
                c.TargetLanguage,
                c.LevelCode,
                PublishedLessonIds = c.Modules
                    .Where(m => m.Status == PublicationStatus.Published)
                    .SelectMany(m => m.Lessons)
                    .Where(l => l.Status == PublicationStatus.Published)
                    .Select(l => l.Id)
                    .ToArray()
            })
            .ToListAsync(cancellationToken);

        var courseIds = courses.Select(c => c.Id).ToArray();
        var enrollmentCounts = courseIds.Length == 0
            ? new Dictionary<Guid, int>()
            : await contentDb.CourseEnrollments
                .AsNoTracking()
                .Where(e => courseIds.Contains(e.CourseId))
                .GroupBy(e => e.CourseId)
                .Select(g => new { CourseId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CourseId, x => x.Count, cancellationToken);

        var allLessonIds = courses.SelectMany(c => c.PublishedLessonIds).ToArray();
        var lessonCompletions = allLessonIds.Length == 0
            ? new Dictionary<Guid, int>()
            : await contentDb.LessonProgresses
                .AsNoTracking()
                .Where(lp => lp.IsCompleted && allLessonIds.Contains(lp.LessonId))
                .GroupBy(lp => lp.LessonId)
                .Select(g => new { LessonId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.LessonId, x => x.Count, cancellationToken);

        var topCourses = courses.Select(c =>
        {
            var enrollments = enrollmentCounts.GetValueOrDefault(c.Id, 0);
            var completedTotal = c.PublishedLessonIds.Sum(id => lessonCompletions.GetValueOrDefault(id, 0));
            var denom = Math.Max(1, enrollments * Math.Max(1, c.PublishedLessonIds.Length));
            var rate = enrollments == 0 ? 0 : Math.Min(100, (int)Math.Round(completedTotal * 100.0 / denom));

            return new TopCourseAnalyticsDto(
                c.Id,
                c.Slug,
                c.Title,
                c.TargetLanguage.Value,
                c.LevelCode,
                enrollments,
                completedTotal,
                c.PublishedLessonIds.Length,
                rate);
        })
        .OrderByDescending(c => c.Enrollments)
        .ThenByDescending(c => c.CompletedLessonsCount)
        .Take(6)
        .ToArray();

        var activityDays = currentActivities.GroupBy(a => DateOnly.FromDateTime(a.OccurredAtUtc.UtcDateTime))
            .ToDictionary(g => g.Key, g => new LearningDay(g.Select(a => a.UserId).Distinct().Count(),
                g.Count(a => a.Kind == LearningActivityKind.LessonCompleted), 0));
        foreach (var group in currentSessions.Where(s => s.CompletedAtUtc.HasValue)
                     .GroupBy(s => DateOnly.FromDateTime(s.CompletedAtUtc!.Value.UtcDateTime)))
        {
            var day = activityDays.GetValueOrDefault(group.Key) ?? new LearningDay(0, 0, 0);
            activityDays[group.Key] = day with { Practice = group.Count() };
        }
        return new(currentActiveLearners, prevActiveLearners, completedLessonsCurrent, completedLessonsPrev, currentSessions.Count, prevPracticeCount, avgPracticeScore, topCourses, activityDays);
    }
}
