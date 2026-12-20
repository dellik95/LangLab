using System.Text.Json;
using LangLab.Content.Domain.Constants;

namespace LangLab.Content.Application.Progress;

internal sealed record LessonActivityRewardItem(string EventKey, int Xp);

/// <summary>
/// Extracts completed individual exercises/activities from a lesson handbook's StateJson
/// so each newly completed exercise earns idempotent XP toward the learner's daily point goal.
/// </summary>
internal static class LessonActivityXpExtractor
{
    private const int MissionMinLength = 10;
    private const int MinimumMatchPairs = 3;
    private const int MaxSections = 32;
    private const int MaxPromptExercises = 32;
    private const int MaxQuizQuestions = 40;

    internal static IReadOnlyList<LessonActivityRewardItem> Extract(PublishedLessonMeta lesson, string? stateJson)
    {
        if (string.IsNullOrWhiteSpace(stateJson) || string.IsNullOrWhiteSpace(lesson.ContentJson))
        {
            return [];
        }

        try
        {
            using var doc = JsonDocument.Parse(stateJson);
            using var handbook = JsonDocument.Parse(lesson.ContentJson);
            var content = handbook.RootElement;
            if (doc.RootElement.ValueKind != JsonValueKind.Object || content.ValueKind != JsonValueKind.Object ||
                ArrayLength(content, "sections") == 0)
            {
                return [];
            }

            var root = doc.RootElement;
            var prefix = $"lesson-item:{lesson.LessonId:N}:";
            var items = new Dictionary<string, int>(StringComparer.Ordinal);

            if (root.TryGetProperty("completedSections", out var sections) && sections.ValueKind == JsonValueKind.Array)
            {
                var sectionPrefix = $"{prefix}sec:";
                var completed = sections.EnumerateArray().Where(s => s.ValueKind == JsonValueKind.String)
                    .Select(s => s.GetString()).ToHashSet(StringComparer.Ordinal);
                foreach (var section in content.GetProperty("sections").EnumerateArray().Take(MaxSections))
                {
                    if (section.ValueKind == JsonValueKind.Object && section.TryGetProperty("id", out var id) &&
                        id.ValueKind == JsonValueKind.String && id.GetString() is { Length: > 0 } key &&
                        sectionPrefix.Length + key.Length <= ContentLimits.EventIdMaxLength && completed.Contains(key))
                        items[sectionPrefix + key] = XpRulesV1.LessonSectionXp;
                }
            }

            if (TryGetCompletedAnswers(root, "matchGameDone", "matchAttempt", out var matches) &&
                matches.EnumerateObject().Count() >= MinimumMatchPairs &&
                matches.EnumerateObject().All(pair => int.TryParse(pair.Name, out var index) && index > 0 &&
                    pair.Value.ValueKind == JsonValueKind.Number && pair.Value.TryGetInt32(out var answer) && answer == index))
            {
                items[$"{prefix}game:match"] = XpRulesV1.LessonGameXp;
            }

            if (TryGetCompletedAnswers(root, "sentenceGameDone", "sentenceAttempt", out var sentences) &&
                sentences.EnumerateObject().All(answer => answer.Value.ValueKind == JsonValueKind.Object &&
                    answer.Value.TryGetProperty("solved", out var solved) && solved.ValueKind == JsonValueKind.True))
            {
                items[$"{prefix}game:sentence"] = XpRulesV1.LessonGameXp;
            }

            if (content.TryGetProperty("practice", out var practice))
            {
                AddIndexedItems(root, "gapSolved", $"{prefix}gap:", XpRulesV1.LessonExerciseXp,
                    Math.Min(MaxPromptExercises, ArrayLength(practice, "gaps")), items);
                AddIndexedItems(root, "translationSolved", $"{prefix}tr:", XpRulesV1.LessonExerciseXp,
                    Math.Min(MaxPromptExercises, ArrayLength(practice, "translations")), items);
            }

            var questions = Math.Min(MaxQuizQuestions, ArrayLength(content, "quiz"));
            if (questions > 0 && root.TryGetProperty("quizAnswers", out var quizAnswers) && quizAnswers.ValueKind == JsonValueKind.Object)
            {
                var quiz = content.GetProperty("quiz");
                foreach (var prop in quizAnswers.EnumerateObject())
                {
                    if (int.TryParse(prop.Name, out var qIdx) && qIdx >= 0 && qIdx < questions &&
                        prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetInt32(out var opt) &&
                        opt >= 0 && opt < ArrayLength(quiz[qIdx], "options"))
                        items[$"{prefix}quiz:{qIdx}"] = XpRulesV1.LessonQuizQuestionXp;
                }
            }

            if (content.TryGetProperty("mission", out var mission) && mission.ValueKind == JsonValueKind.Object)
            {
                var wroteText = root.TryGetProperty("missionText", out var text) && text.ValueKind == JsonValueKind.String &&
                    text.GetString()?.Trim().Length >= MissionMinLength;
                var criteriaCount = ArrayLength(mission, "criteria");
                var metCriterion = root.TryGetProperty("missionCriteria", out var criteria) &&
                    criteria.ValueKind == JsonValueKind.Array && criteria.EnumerateArray().Any(item =>
                        item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out var i) && i >= 0 && i < criteriaCount);
                if (wroteText || metCriterion)
                    items[$"{prefix}mission"] = XpRulesV1.LessonMissionXp;
            }

            return items.Select(kvp => new LessonActivityRewardItem(kvp.Key, kvp.Value)).ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool TryGetCompletedAnswers(JsonElement state, string flag, string attemptName, out JsonElement answers)
    {
        answers = default;
        return state.TryGetProperty(flag, out var done) && done.ValueKind == JsonValueKind.True &&
            state.TryGetProperty(attemptName, out var attempt) && attempt.ValueKind == JsonValueKind.Object &&
            attempt.TryGetProperty("answers", out answers) && answers.ValueKind == JsonValueKind.Object &&
            answers.EnumerateObject().Any();
    }

    private static int ArrayLength(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var array) &&
        array.ValueKind == JsonValueKind.Array ? array.GetArrayLength() : 0;

    private static void AddIndexedItems(
        JsonElement root,
        string propertyName,
        string keyPrefix,
        int xp,
        int maxCount,
        Dictionary<string, int> items)
    {
        if (!root.TryGetProperty(propertyName, out var arr) || arr.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        var count = 0;
        foreach (var entry in arr.EnumerateArray())
        {
            if (count >= maxCount) break;
            if (entry.ValueKind == JsonValueKind.Number && entry.TryGetInt32(out var idx) && idx >= 0 && idx < maxCount)
            {
                items[$"{keyPrefix}{idx}"] = xp;
                count++;
            }
        }
    }
}
