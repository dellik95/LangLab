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

        var periods = await activitiesBase.Where(a => a.OccurredAtUtc >= prevStartOffset)
            .GroupBy(a => a.OccurredAtUtc >= currentStartOffset)
            .Select(g => new { Current = g.Key, Active = g.Select(a => a.UserId).Distinct().Count(),
                Lessons = g.Count(a => a.Kind == LearningActivityKind.LessonCompleted) })
            .ToDictionaryAsync(p => p.Current, cancellationToken);
        var current = periods.GetValueOrDefault(true);
        var previous = periods.GetValueOrDefault(false);
        var activityDays = await activitiesBase.Where(a => a.OccurredAtUtc >= currentStartOffset)
            .GroupBy(a => EF.Functions.DateDiffDay(DateTimeOffset.UnixEpoch, a.OccurredAtUtc))
            .Select(g => new { Day = g.Key, Active = g.Select(a => a.UserId).Distinct().Count(),
                Lessons = g.Count(a => a.Kind == LearningActivityKind.LessonCompleted) })
            .ToDictionaryAsync(g => DateOnly.FromDateTime(DateTime.UnixEpoch).AddDays(g.Day), g => new LearningDay(g.Active, g.Lessons, 0), cancellationToken);

        var sessionsBase = contentDb.ExerciseSessions.AsNoTracking().Where(s => s.Status == ExerciseSessionStatus.Completed);
        if (langCodeFilter.HasValue)
        {
            sessionsBase = sessionsBase.Where(s => s.TargetLanguage == langCodeFilter.Value);
        }

        var currentSessions = await sessionsBase
            .Where(s => s.CompletedAtUtc >= currentStartOffset)
            .GroupBy(s => EF.Functions.DateDiffDay(DateTimeOffset.UnixEpoch, s.CompletedAtUtc!.Value))
            .Select(g => new { Day = g.Key, Count = g.Count(), Score = g.Sum(s => (long)s.ScorePercent) })
            .ToListAsync(cancellationToken);

        var prevPracticeCount = await sessionsBase
            .CountAsync(s => s.CompletedAtUtc >= prevStartOffset && s.CompletedAtUtc < currentStartOffset, cancellationToken);

        var sessionCount = currentSessions.Sum(g => g.Count);
        var avgPracticeScore = sessionCount == 0
            ? 0.0
            : Math.Round((double)currentSessions.Sum(g => g.Score) / sessionCount, 1);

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

        foreach (var group in currentSessions)
        {
            var date = DateOnly.FromDateTime(DateTime.UnixEpoch).AddDays(group.Day);
            var day = activityDays.GetValueOrDefault(date) ?? new LearningDay(0, 0, 0);
            activityDays[date] = day with { Practice = group.Count };
        }
        return new(current?.Active ?? 0, previous?.Active ?? 0, current?.Lessons ?? 0, previous?.Lessons ?? 0,
            sessionCount, prevPracticeCount, avgPracticeScore, topCourses, activityDays);
    }
}
