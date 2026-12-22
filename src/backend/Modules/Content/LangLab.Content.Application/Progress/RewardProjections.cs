using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Progress;

internal static class RewardProjections
{
    internal const int SecondsPerMinute = (int)TimeSpan.SecondsPerMinute;

    internal static (IReadOnlyList<CourseProgressItemDto> Courses, NextLessonRecommendationDto? Recommendation)
        BuildCoursesAndRecommendation(IReadOnlyList<ProgressLesson> lessons)
    {
        if (lessons.Count == 0) return ([], null);

        var courses = lessons.GroupBy(l => l.Lesson.CourseId)
            .Select(group =>
            {
                var ordered = group.OrderBy(l => l.Lesson.ModulePosition).ThenBy(l => l.Lesson.LessonPosition).ToArray();
                var first = ordered[0].Lesson;
                var completed = ordered.Count(l => l.IsCompleted);
                var next = ordered.Where(l => !l.IsCompleted && (l.ProgressPercent > 0 || !string.IsNullOrWhiteSpace(l.LastSectionId)))
                    .MaxBy(l => l.UpdatedAtUtc) ?? ordered.FirstOrDefault(l => !l.IsCompleted) ?? ordered[^1];
                var item = new CourseProgressItemDto(first.CourseId, first.CourseSlug, first.CourseTitle,
                    first.CourseLevelCode, first.CourseCoverUrl, ordered.Length, completed, ComputePercent(completed, ordered.Length),
                    ordered.Max(l => l.UpdatedAtUtc), next.Lesson.LessonId);
                return (Item: item, Next: next);
            })
            .OrderByDescending(g => g.Item.LastActivityAtUtc)
            .ThenBy(g => g.Item.LevelCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Item.Title, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var selected = courses.FirstOrDefault(g => !g.Next.IsCompleted, courses[0]);
        var targetLesson = selected.Next.Lesson;
        var recommendation = new NextLessonRecommendationDto(
            selected.Item.CourseId,
            selected.Item.Slug,
            selected.Item.Title,
            selected.Item.LevelCode,
            targetLesson.ModuleId,
            targetLesson.ModuleTitle,
            targetLesson.LessonId,
            targetLesson.LessonTitle,
            selected.Next.LastSectionId,
            selected.Next.ProgressPercent,
            selected.Item.ProgressPercent,
            selected.Item.CompletedLessons,
            selected.Item.TotalLessons);

        return (courses.Select(g => g.Item).ToArray(), recommendation);
    }

    internal static IReadOnlyList<WeeklyActivityDayDto> BuildActivitySeries(
        DateOnly fromDate, int periodDays, IReadOnlyDictionary<DateOnly, ProgressDay> days, int dailyGoalPoints)
    {
        var series = new List<WeeklyActivityDayDto>(periodDays);
        for (var i = 0; i < periodDays; i++)
        {
            var date = fromDate.AddDays(i);
            days.TryGetValue(date, out var day);
            series.Add(new WeeklyActivityDayDto(date, ToDayKey(date.DayOfWeek),
                (day?.StudySeconds ?? 0) / SecondsPerMinute, day?.LessonsCompleted ?? 0,
                day?.Xp.Total ?? 0, day?.Xp.GoalMet(dailyGoalPoints) ?? false));
        }
        return series;
    }

    internal static IReadOnlyList<RecentActivityItemDto> MapRecentActivity(
        IReadOnlyList<LearningActivity> activities,
        IReadOnlyList<ProgressLesson> publishedLessons)
    {
        var metaByLessonId = publishedLessons.ToDictionary(l => l.Lesson.LessonId, l => l.Lesson);

        return activities.Select(a =>
        {
            PublishedLessonMeta? meta = null;
            if (a.LessonId is { } lid)
            {
                metaByLessonId.TryGetValue(lid, out meta);
            }
            var xpDelta = a.Kind switch
            {
                LearningActivityKind.LessonCompleted => XpRulesV1.LessonCompletedXp,
                LearningActivityKind.PracticeCompleted => XpRulesV1.PracticeCompletedXp,
                LearningActivityKind.DailyGoalMet => XpRulesV1.DailyGoalMetXp,
                _ => 0
            };

            return new RecentActivityItemDto(
                a.Id,
                a.LessonId,
                meta?.LessonTitle ?? string.Empty,
                meta?.CourseTitle ?? string.Empty,
                a.Kind.ToString(),
                Math.Max(a.DurationSec > 0 ? 1 : 0, a.DurationSec / SecondsPerMinute),
                xpDelta,
                a.OccurredAtUtc);
        }).ToArray();
    }

    internal static int ComputePercent(int completed, int total)
    {
        if (total <= 0)
        {
            return 0;
        }

        var pct = (int)Math.Round((completed * 100.0) / total, MidpointRounding.AwayFromZero);
        return Math.Clamp(pct, ContentLimits.MinProgressPercent, ContentLimits.MaxProgressPercent);
    }

    internal static string ToDayKey(DayOfWeek dayOfWeek) => dayOfWeek switch
    {
        DayOfWeek.Monday => "mon",
        DayOfWeek.Tuesday => "tue",
        DayOfWeek.Wednesday => "wed",
        DayOfWeek.Thursday => "thu",
        DayOfWeek.Friday => "fri",
        DayOfWeek.Saturday => "sat",
        DayOfWeek.Sunday => "sun",
        _ => "mon"
    };

    internal static string NormalizeTimezone(string? timezone) =>
        string.IsNullOrWhiteSpace(timezone) ? "UTC" : timezone.Trim();

    internal static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();
}
