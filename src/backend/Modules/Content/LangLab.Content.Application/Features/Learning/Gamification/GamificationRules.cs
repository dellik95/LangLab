using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Content.Application.Features.Learning.Gamification;

internal static class GamificationRules
{
    internal static int ResolveMetricValue(string metricKey, UserGamificationMetrics m) =>
        metricKey.ToLowerInvariant() switch
        {
            "lessons_completed" => m.CompletedLessons,
            "streak_days" => Math.Max(m.CurrentStreak, m.LongestStreak),
            "total_xp" => m.TotalXp,
            "words_saved" => m.SavedWords,
            "practice_sessions" => m.CompletedPracticeSessions,
            "perfect_sessions" => m.PerfectPracticeSessions,
            "daily_xp" => m.TodayXp,
            "daily_lessons" => m.TodayLessons,
            "daily_practice" => m.TodayPracticeSessions,
            "daily_srs" => m.TodaySrsReviews,
            _ => 0
        };

    internal static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();

    internal static string NormalizeTimezone(string? tz) =>
        string.IsNullOrWhiteSpace(tz) ? "UTC" : tz.Trim();
}
