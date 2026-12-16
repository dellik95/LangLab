using System.Text.Json;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Progress.RewardProjections;
using static LangLab.Content.Application.Progress.StudentRewards;

namespace LangLab.Content.Application.Progress;

public sealed class GetProgressOverviewQueryHandler(
    IStudentProgressRepository repository,
    StudentRewards studentRewards)
{
    private const int RecentProgressActivityLimit = 10;

    public async Task<StudentProgressOverviewDto> HandleAsync(
        Guid userId,
        int? requestedPeriodDays,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = studentRewards._timeProvider.GetUtcNow();
        var timezone = NormalizeTimezone(preferences.Timezone);
        var todayLocalDate = StreakCalculator.ToLocalDate(nowUtc, timezone);
        var targetLanguage = LanguageCode.FromTrusted(NormalizeLanguage(preferences.ActiveTargetLanguage));
        var dailyGoalMinutes = NormalizeDailyGoal(preferences.DailyMinutes);
        var periodDays = Math.Clamp(
            requestedPeriodDays ?? ContentLimits.DefaultDashboardPeriodDays,
            1,
            ContentLimits.MaxProgressPeriodDays);

        var rewards = await studentRewards.BuildRewardsSummaryAsync(
            userId,
            targetLanguage,
            todayLocalDate,
            dailyGoalMinutes,
            cancellationToken);

        var publishedLessons = await repository.GetPublishedLessonsByLanguageAsync(targetLanguage, cancellationToken);
        var lessonIds = publishedLessons.Select(l => l.LessonId).ToArray();
        var progresses = lessonIds.Length == 0
            ? []
            : await repository.GetUserLessonProgressesAsync(userId, lessonIds, cancellationToken);
        var progressByLessonId = progresses.ToDictionary(p => p.LessonId);

        var (courses, nextGoal) = BuildCoursesAndRecommendation(publishedLessons, progressByLessonId);

        var totalPublishedLessons = publishedLessons.Count;
        var totalCompletedPublished = publishedLessons.Count(l =>
            progressByLessonId.TryGetValue(l.LessonId, out var p) && p.IsCompleted);
        var overallPercent = ComputePercent(totalCompletedPublished, totalPublishedLessons);

        var fromDate = todayLocalDate.AddDays(-(periodDays - 1));
        var activities = await repository.GetActivitiesInRangeAsync(userId, targetLanguage, fromDate, todayLocalDate, cancellationToken);
        var xpTransactions = await repository.GetXpTransactionsInRangeAsync(userId, targetLanguage, fromDate, todayLocalDate, cancellationToken);
        var series = BuildActivitySeries(fromDate, periodDays, activities, xpTransactions, dailyGoalMinutes);

        var completedLessonsInPeriod = activities.Count(a => a.Kind == LearningActivityKind.LessonCompleted);
        var studyMinutesInPeriod = activities.Sum(a => a.DurationSec) / 60;
        var xpInPeriod = xpTransactions.Sum(x => x.Delta);

        var skills = BuildSkillProgress(publishedLessons, progressByLessonId);

        var recentRaw = await repository.GetRecentActivitiesAsync(userId, targetLanguage, RecentProgressActivityLimit, cancellationToken);
        var recentActivity = MapRecentActivity(recentRaw, publishedLessons);

        return new StudentProgressOverviewDto(
            targetLanguage.Value,
            periodDays,
            rewards,
            overallPercent,
            totalPublishedLessons,
            completedLessonsInPeriod,
            studyMinutesInPeriod,
            xpInPeriod,
            series,
            skills,
            courses,
            recentActivity,
            nextGoal);
    }

    private static IReadOnlyList<SkillProgressDto> BuildSkillProgress(
        IReadOnlyList<PublishedLessonMeta> lessons,
        IReadOnlyDictionary<Guid, LessonProgress> progressByLessonId)
    {
        var skillDefs = new (string Key, string[] SectionTypes)[]
        {
            ("reading", ["dialogue", "reading", "culture", "intro", "theory"]),
            ("writing", ["sentenceBuilder", "sentence-builder", "writing", "fillBlank"]),
            ("grammar", ["grammar", "table", "rule", "pronunciation", "alphabet"]),
            ("vocabulary", ["vocabulary", "flashcards", "phrasebook"]),
            ("listening", ["audio", "dialogue", "pronunciation", "alphabet", "listening"]),
            ("practice", ["quiz", "wordMatch", "word-match", "sentenceBuilder", "practice"])
        };

        var lessonSections = lessons.ToDictionary(
            l => l.LessonId,
            l => ExtractSectionTokens(l.ContentJson));

        var result = new List<SkillProgressDto>(skillDefs.Length);
        foreach (var (key, types) in skillDefs)
        {
            var matching = lessons
                .Where(l => lessonSections[l.LessonId].Overlaps(types))
                .ToArray();

            var pool = matching.Length > 0 ? matching : lessons.ToArray();
            var targetCount = pool.Length;
            if (targetCount == 0)
            {
                result.Add(new SkillProgressDto(key, 0, 0, 0));
                continue;
            }

            var completedCount = pool.Count(l =>
                progressByLessonId.TryGetValue(l.LessonId, out var p) && p.IsCompleted);

            var weightedSum = pool.Sum(l =>
                progressByLessonId.TryGetValue(l.LessonId, out var p)
                    ? (p.IsCompleted ? 100 : p.ProgressPercent)
                    : 0);
            var percent = (int)Math.Round(weightedSum / (double)targetCount, MidpointRounding.AwayFromZero);

            result.Add(new SkillProgressDto(
                key,
                Math.Clamp(percent, ContentLimits.MinProgressPercent, ContentLimits.MaxProgressPercent),
                completedCount,
                targetCount));
        }

        return result;
    }

    private static HashSet<string> ExtractSectionTokens(string? contentJson)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(contentJson))
        {
            return tokens;
        }

        try
        {
            using var doc = JsonDocument.Parse(contentJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return tokens;
            }

            if (doc.RootElement.TryGetProperty("sections", out var sections) && sections.ValueKind == JsonValueKind.Array)
            {
                foreach (var section in sections.EnumerateArray())
                {
                    if (section.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String)
                    {
                        var val = typeProp.GetString();
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            tokens.Add(val);
                        }
                    }

                    if (section.TryGetProperty("kind", out var kindProp) && kindProp.ValueKind == JsonValueKind.String)
                    {
                        var val = kindProp.GetString();
                        if (!string.IsNullOrWhiteSpace(val))
                        {
                            tokens.Add(val);
                        }
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed handbook JSON when computing skill breakdown
        }

        return tokens;
    }
}
