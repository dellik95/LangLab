using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Progress;

using static StudentRewards;

internal static class RewardProjections
{
    internal static (IReadOnlyList<CourseProgressItemDto> Courses, NextLessonRecommendationDto? Recommendation)
        BuildCoursesAndRecommendation(
            IReadOnlyList<PublishedLessonMeta> publishedLessons,
            IReadOnlyDictionary<Guid, LessonProgress> progressByLessonId)
    {
        if (publishedLessons.Count == 0)
        {
            return ([], null);
        }

        var courseGroups = publishedLessons
            .GroupBy(l => l.CourseId)
            .Select(group =>
            {
                var ordered = group
                    .OrderBy(l => l.ModulePosition)
                    .ThenBy(l => l.LessonPosition)
                    .ToArray();

                var first = ordered[0];
                var total = ordered.Length;
                var completed = ordered.Count(l =>
                    progressByLessonId.TryGetValue(l.LessonId, out var p) && p.IsCompleted);
                var percent = ComputePercent(completed, total);

                DateTimeOffset? lastActivity = ordered
                    .Select(l => progressByLessonId.TryGetValue(l.LessonId, out var p) ? (DateTimeOffset?)p.UpdatedAtUtc : null)
                    .Where(dt => dt.HasValue)
                    .OrderByDescending(dt => dt!.Value)
                    .FirstOrDefault();

                var inProgressLesson = ordered
                    .Where(l => progressByLessonId.TryGetValue(l.LessonId, out var p) && !p.IsCompleted &&
                        (p.ProgressPercent > 0 || !string.IsNullOrWhiteSpace(p.LastSectionId)))
                    .OrderByDescending(l => progressByLessonId[l.LessonId].UpdatedAtUtc)
                    .FirstOrDefault();

                var nextLesson = inProgressLesson
                    ?? ordered.FirstOrDefault(l =>
                        !progressByLessonId.TryGetValue(l.LessonId, out var p) || !p.IsCompleted)
                    ?? ordered[^1];

                return new
                {
                    Ordered = ordered,
                    NextLesson = nextLesson,
                    HasIncomplete = completed < total,
                    LastActivity = lastActivity,
                    Item = new CourseProgressItemDto(
                        first.CourseId,
                        first.CourseSlug,
                        first.CourseTitle,
                        first.CourseLevelCode,
                        first.CourseCoverUrl,
                        total,
                        completed,
                        percent,
                        lastActivity,
                        nextLesson.LessonId)
                };
            })
            .OrderByDescending(g => g.LastActivity.HasValue)
            .ThenByDescending(g => g.LastActivity)
            .ThenBy(g => g.Item.LevelCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Item.Title, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var selectedGroup = courseGroups.FirstOrDefault(g => g.LastActivity.HasValue && g.HasIncomplete)
            ?? courseGroups.FirstOrDefault(g => g.HasIncomplete)
            ?? courseGroups.First();

        var targetLesson = selectedGroup.NextLesson;
        progressByLessonId.TryGetValue(targetLesson.LessonId, out var targetProgress);

        var recommendation = new NextLessonRecommendationDto(
            selectedGroup.Item.CourseId,
            selectedGroup.Item.Slug,
            selectedGroup.Item.Title,
            selectedGroup.Item.LevelCode,
            targetLesson.ModuleId,
            targetLesson.ModuleTitle,
            targetLesson.LessonId,
            targetLesson.LessonTitle,
            targetProgress?.LastSectionId,
            targetProgress?.ProgressPercent ?? 0,
            selectedGroup.Item.ProgressPercent,
            selectedGroup.Item.CompletedLessons,
            selectedGroup.Item.TotalLessons);

        return (courseGroups.Select(g => g.Item).ToArray(), recommendation);
    }

    internal static IReadOnlyList<WeeklyActivityDayDto> BuildActivitySeries(
        DateOnly fromDate,
        int periodDays,
        IReadOnlyList<LearningActivity> activities,
        IReadOnlyList<XpTransaction> xpTransactions,
        int dailyGoalPoints)
    {
        var activityByDate = activities
            .GroupBy(a => a.LocalDate)
            .ToDictionary(
                g => g.Key,
                g => (
                    StudySeconds: g.Sum(x => x.DurationSec),
                    LessonsCompleted: g.Count(x => x.Kind == LearningActivityKind.LessonCompleted),
                    HasGoalMetEvent: g.Any(x => x.Kind == LearningActivityKind.DailyGoalMet)));

        var xpByDate = xpTransactions
            .GroupBy(x => x.LocalDate)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Delta));

        var series = new List<WeeklyActivityDayDto>(periodDays);
        for (var i = 0; i < periodDays; i++)
        {
            var date = fromDate.AddDays(i);
            activityByDate.TryGetValue(date, out var dayStats);
            xpByDate.TryGetValue(date, out var xp);

            var studyMinutes = dayStats.StudySeconds / SecondsPerMinute;
            var goalMet = dayStats.HasGoalMetEvent || xp >= dailyGoalPoints;

            series.Add(new WeeklyActivityDayDto(
                date,
                ToDayKey(date.DayOfWeek),
                studyMinutes,
                dayStats.LessonsCompleted,
                xp,
                goalMet));
        }

        return series;
    }

    internal static IReadOnlyList<RecentActivityItemDto> MapRecentActivity(
        IReadOnlyList<LearningActivity> activities,
        IReadOnlyList<PublishedLessonMeta> publishedLessons)
    {
        var metaByLessonId = publishedLessons.ToDictionary(l => l.LessonId);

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

    internal static string? NormalizeEventId(string? eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId))
        {
            return null;
        }

        var trimmed = eventId.Trim();
        return trimmed.Length <= ContentLimits.EventIdMaxLength
            ? trimmed
            : trimmed[..ContentLimits.EventIdMaxLength];
    }
}
