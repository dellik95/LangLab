using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Exercises;

internal static class PracticeSessionMapping
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    internal static string? GetRequiredEntitlement(ExerciseType type) => type switch
    {
        ExerciseType.FreeWriting => EntitlementKeys.AiWritingReview,
        ExerciseType.RoleplayPrompt => EntitlementKeys.AiRoleplay,
        ExerciseType.SpokenResponse => EntitlementKeys.AiPronunciation,
        _ => null,
    };

    internal static bool IsExerciseTypeAllowed(ExerciseType type, UserEntitlementSnapshot? entitlements)
    {
        var required = GetRequiredEntitlement(type);
        if (required is null || entitlements is null)
        {
            return true;
        }

        return entitlements.HasEntitlement(required);
    }

    internal static string BuildPromptSnapshotJson(Exercise ex)
    {
        var payloadElement = ParseOrEmptyObject(ex.PayloadJson);
        var snapshot = new StoredPromptSnapshot(
            ex.Id,
            ex.Version,
            ex.TargetLanguage.Value,
            ex.InstructionLocale,
            ex.LevelCode,
            ex.Type,
            ex.Difficulty,
            ex.AccentPolicy,
            ex.Direction,
            ex.Topic,
            ex.Prompt,
            ex.Hint,
            ex.Explanation,
            payloadElement);
        return JsonSerializer.Serialize(snapshot, JsonOptions);
    }

    internal static ExerciseSessionDto MapSessionDto(ExerciseSession session)
    {
        var ordered = session.Items.OrderBy(i => i.Position).ToArray();
        var itemDtos = ordered.Select(item =>
        {
            var snap = JsonSerializer.Deserialize<StoredPromptSnapshot>(item.PromptSnapshotJson, JsonOptions)!;
            var safePayload = snap.Type == ExerciseType.Dictation
                ? SanitizeDictationPayload(snap.Payload)
                : snap.Payload;

            var publicPrompt = new PublicExercisePromptDto(
                snap.ExerciseId,
                snap.Version,
                snap.TargetLanguage,
                snap.InstructionLocale,
                snap.LevelCode,
                snap.Type,
                snap.Difficulty,
                snap.AccentPolicy,
                snap.Direction,
                snap.Topic,
                snap.Prompt,
                !string.IsNullOrWhiteSpace(snap.Hint),
                snap.Hint,
                safePayload);

            var feedback = string.IsNullOrWhiteSpace(item.LastFeedbackJson)
                ? null
                : JsonSerializer.Deserialize<GradeResultDto>(item.LastFeedbackJson, JsonOptions);

            var isDictation = item.ExerciseType == ExerciseType.Dictation;
            return new ExerciseSessionItemDto(
                item.Id,
                item.ExerciseId,
                item.ExerciseVersion,
                item.Position,
                publicPrompt,
                item.IsAnswered,
                item.IsCorrect,
                item.Score,
                item.UsedHint,
                item.AccentWarning,
                feedback,
                item.IsSkipped,
                item.GradeStatus,
                item.DraftAnswerJson,
                AudioUrl: isDictation ? $"/api/exercise-sessions/{session.Id}/items/{item.Id}/audio" : null,
                HasTranscript: isDictation);
        }).ToArray();

        var answered = itemDtos.Count(i => i.IsAnswered);
        var correct = itemDtos.Count(i => i.IsAnswered && i.IsCorrect);
        var errors = itemDtos.Count(i => i.IsAnswered && !i.IsCorrect);
        var currentIndex = FindNextUnansweredIndex(ordered);

        return new ExerciseSessionDto(
            session.Id,
            session.TargetLanguage.Value,
            session.LessonId,
            session.CourseSlug,
            session.Mode,
            session.Status,
            session.SourceSessionId,
            session.StartedAtUtc,
            session.CompletedAtUtc,
            session.TotalItems,
            answered,
            session.Status == ExerciseSessionStatus.Completed ? session.CorrectItems : correct,
            currentIndex,
            session.ScorePercent,
            session.XpAwarded,
            errors,
            itemDtos);
    }

    internal static int FindNextUnansweredIndex(IReadOnlyList<ExerciseSessionItem> orderedItems)
    {
        for (var i = 0; i < orderedItems.Count; i++)
        {
            if (!orderedItems[i].IsAnswered)
            {
                return i;
            }
        }

        return Math.Max(0, orderedItems.Count - 1);
    }

    internal static JsonElement ParseOrEmptyObject(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            using var empty = JsonDocument.Parse("{}");
            return empty.RootElement.Clone();
        }
    }

    internal static string NormalizeLanguage(string? language) =>
        string.IsNullOrWhiteSpace(language) ? DefaultLocales.Spanish : language.Trim().ToLowerInvariant();

    internal static JsonElement SanitizeDictationPayload(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
        {
            return payload;
        }

        var filtered = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var prop in payload.EnumerateObject())
        {
            if (prop.Name.Equals("audioText", StringComparison.OrdinalIgnoreCase) ||
                prop.Name.Equals("transcript", StringComparison.OrdinalIgnoreCase) ||
                prop.Name.Equals("answer", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            filtered[prop.Name] = prop.Value.Clone();
        }

        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(filtered, JsonOptions));
        return doc.RootElement.Clone();
    }

    internal sealed record StoredPromptSnapshot(
        Guid ExerciseId,
        int Version,
        string TargetLanguage,
        string InstructionLocale,
        string LevelCode,
        ExerciseType Type,
        ExerciseDifficulty Difficulty,
        AccentPolicy AccentPolicy,
        TranslationDirection? Direction,
        string Topic,
        string Prompt,
        string? Hint,
        string Explanation,
        JsonElement Payload);
}
