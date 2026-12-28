using System.Text.Json;
using LangLab.Content.Domain.Constants;
using static LangLab.Content.Application.Features.Curriculum.Handbooks.HandbookJson;

namespace LangLab.Content.Application.Features.Learning.Progress;

internal sealed record LessonActivityRewardItem(string EventKey, int Xp);

/// <summary>
/// Extracts completed individual exercises/activities from a lesson handbook's StateJson
/// (supporting both v2 page-builder section blocks and legacy top-level v1 fields)
/// so each newly completed exercise earns idempotent XP toward the learner's daily point goal.
/// </summary>
internal static class LessonActivityXpExtractor
{
    private const int MissionMinLength = 10;
    private const int MaxSections = 32;
    private const int MaxPromptExercises = 32;
    private const int MaxQuizQuestions = 40;
    private const int MaxTrueFalseItems = 40;
    private const int MaxCategorizeBlocks = 16;
    private const int MaxListeningQuestions = 40;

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

            var matchDone = TryGetCompletedAnswers(root, "matchGameDone", "matchAttempt", out var matches);
            var sentenceDone = TryGetCompletedAnswers(root, "sentenceGameDone", "sentenceAttempt", out var sentences);
            if (matchDone || sentenceDone)
            {
                foreach (var games in HandbookGames.PublishedVariants(content))
                {
                    if (matchDone && games.MatchesCompleted(matches))
                        items[$"{prefix}game:match"] = XpRulesV1.LessonGameXp;
                    if (sentenceDone && games.SentencesCompleted(sentences))
                        items[$"{prefix}game:sentence"] = XpRulesV1.LessonGameXp;
                }
            }

            // Collect exercise counts across BOTH v2 page-builder blocks AND legacy top-level fields.
            var gapCount = 0;
            var translationCount = 0;
            var quizOptionCounts = new List<int>();
            var trueFalseCount = 0;
            var categorizeCount = 0;
            var listeningOptionCounts = new List<int>();
            var hasMission = false;
            var missionCriteriaCount = 0;

            foreach (var section in content.GetProperty("sections").EnumerateArray().Take(MaxSections))
            {
                foreach (var blk in Items(section, "blocks"))
                {
                    if (IsHiddenInStudentView(blk)) continue;

                    var blkPractice = Property(blk, "practice");
                    if (blkPractice.ValueKind == JsonValueKind.Object)
                    {
                        gapCount += ArrayLength(blkPractice, "gaps");
                        translationCount += ArrayLength(blkPractice, "translations");
                    }

                    foreach (var q in Items(blk, "quiz"))
                        quizOptionCounts.Add(ArrayLength(q, "options"));

                    trueFalseCount += ArrayLength(blk, "trueFalse");

                    var blkCategorize = Property(blk, "categorize");
                    if (blkCategorize.ValueKind == JsonValueKind.Object && ArrayLength(blkCategorize, "items") > 0)
                        categorizeCount++;

                    var blkListening = Property(blk, "listening");
                    if (blkListening.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var q in Items(blkListening, "questions"))
                            listeningOptionCounts.Add(ArrayLength(q, "options"));
                    }

                    var blkMission = Property(blk, "mission");
                    if (blkMission.ValueKind == JsonValueKind.Object)
                    {
                        hasMission = true;
                        missionCriteriaCount += ArrayLength(blkMission, "criteria");
                    }
                }
            }

            // Legacy v1 top-level fields (only present when not normalized to v2 blocks)
            if (content.TryGetProperty("practice", out var legacyPractice) && legacyPractice.ValueKind == JsonValueKind.Object)
            {
                gapCount += ArrayLength(legacyPractice, "gaps");
                translationCount += ArrayLength(legacyPractice, "translations");
            }

            foreach (var q in Items(content, "quiz"))
                quizOptionCounts.Add(ArrayLength(q, "options"));

            if (content.TryGetProperty("mission", out var legacyMission) && legacyMission.ValueKind == JsonValueKind.Object)
            {
                hasMission = true;
                missionCriteriaCount += ArrayLength(legacyMission, "criteria");
            }

            AddIndexedItems(root, "gapSolved", $"{prefix}gap:", XpRulesV1.LessonExerciseXp,
                Math.Min(MaxPromptExercises, gapCount), items);
            AddIndexedItems(root, "translationSolved", $"{prefix}tr:", XpRulesV1.LessonExerciseXp,
                Math.Min(MaxPromptExercises, translationCount), items);

            AddQuizAnswers(root, "quizAnswers", $"{prefix}quiz:", XpRulesV1.LessonQuizQuestionXp,
                quizOptionCounts, MaxQuizQuestions, items);

            AddBooleanAnswers(root, "trueFalseAnswers", $"{prefix}tf:", XpRulesV1.LessonExerciseXp,
                Math.Min(MaxTrueFalseItems, trueFalseCount), items);

            AddIndexedItems(root, "categorizeSolved", $"{prefix}cat:", XpRulesV1.LessonGameXp,
                Math.Min(MaxCategorizeBlocks, categorizeCount), items);

            AddQuizAnswers(root, "listeningAnswers", $"{prefix}listen:", XpRulesV1.LessonQuizQuestionXp,
                listeningOptionCounts, MaxListeningQuestions, items);

            if (hasMission)
            {
                var wroteText = root.TryGetProperty("missionText", out var text) && text.ValueKind == JsonValueKind.String &&
                    text.GetString()?.Trim().Length >= MissionMinLength;
                var metCriterion = root.TryGetProperty("missionCriteria", out var criteria) &&
                    criteria.ValueKind == JsonValueKind.Array && criteria.EnumerateArray().Any(item =>
                        item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out var i) && i >= 0 && i < missionCriteriaCount);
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

    private static bool IsHiddenInStudentView(JsonElement block) =>
        Property(block, "behavior") is { ValueKind: JsonValueKind.Object } behavior &&
        Property(behavior, "hiddenInStudentView").ValueKind == JsonValueKind.True;

    private static bool TryGetCompletedAnswers(JsonElement state, string flag, string attemptName, out JsonElement answers)
    {
        answers = default;
        return state.TryGetProperty(flag, out var done) && done.ValueKind == JsonValueKind.True &&
            state.TryGetProperty(attemptName, out var attempt) && attempt.ValueKind == JsonValueKind.Object &&
            attempt.TryGetProperty("answers", out answers) && answers.ValueKind == JsonValueKind.Object &&
            answers.EnumerateObject().Any();
    }

    private static void AddQuizAnswers(
        JsonElement root,
        string propertyName,
        string keyPrefix,
        int xp,
        IReadOnlyList<int> optionCounts,
        int maxQuestions,
        Dictionary<string, int> items)
    {
        var questions = Math.Min(maxQuestions, optionCounts.Count);
        if (questions <= 0 || !root.TryGetProperty(propertyName, out var answers) || answers.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var prop in answers.EnumerateObject())
        {
            if (int.TryParse(prop.Name, out var qIdx) && qIdx >= 0 && qIdx < questions &&
                prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetInt32(out var opt) &&
                opt >= 0 && opt < optionCounts[qIdx])
            {
                items[$"{keyPrefix}{qIdx}"] = xp;
            }
        }
    }

    private static void AddBooleanAnswers(
        JsonElement root,
        string propertyName,
        string keyPrefix,
        int xp,
        int itemCount,
        Dictionary<string, int> items)
    {
        if (itemCount <= 0 || !root.TryGetProperty(propertyName, out var answers) || answers.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var prop in answers.EnumerateObject())
        {
            if (int.TryParse(prop.Name, out var idx) && idx >= 0 && idx < itemCount &&
                prop.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                items[$"{keyPrefix}{idx}"] = xp;
            }
        }
    }

    private static void AddIndexedItems(
        JsonElement root,
        string propertyName,
        string keyPrefix,
        int xp,
        int exerciseCount,
        Dictionary<string, int> items)
    {
        if (exerciseCount <= 0 || !root.TryGetProperty(propertyName, out var arr) || arr.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var entry in arr.EnumerateArray())
        {
            if (entry.ValueKind == JsonValueKind.Number && entry.TryGetInt32(out var idx) && idx >= 0 && idx < exerciseCount)
            {
                items[$"{keyPrefix}{idx}"] = xp;
            }
        }
    }
}
