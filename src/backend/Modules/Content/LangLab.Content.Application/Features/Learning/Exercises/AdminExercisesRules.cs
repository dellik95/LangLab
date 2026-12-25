using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Learning.Exercises;

internal static class AdminExercisesRules
{
    public static PublicExercisePromptDto ToPublicPrompt(Exercise ex)
    {
        JsonElement payload;
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(ex.PayloadJson) ? "{}" : ex.PayloadJson);
            payload = doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            using var empty = JsonDocument.Parse("{}");
            payload = empty.RootElement.Clone();
        }

        return new PublicExercisePromptDto(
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
            !string.IsNullOrWhiteSpace(ex.Hint),
            ex.Hint,
            payload);
    }

    internal static DomainFailure? ValidateAnswerKeyForType(
        ExerciseType type,
        string answerKeyJson,
        IReadOnlyList<string>? options)
    {
        if (string.IsNullOrWhiteSpace(answerKeyJson))
        {
            return ValidationFailure.ForField("answerKeyJson", "Answer key JSON is required.");
        }

        try
        {
            using var doc = JsonDocument.Parse(answerKeyJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return ValidationFailure.ForField("answerKeyJson", "Answer key must be a JSON object.");
            }

            switch (type)
            {
                case ExerciseType.MultipleChoice:
                    if (!root.TryGetProperty("correctIndex", out var idxProp) || !idxProp.TryGetInt32(out var idx))
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Multiple choice answer key requires a numeric 'correctIndex'.");
                    }

                    var optCount = options?.Count ?? 0;
                    if (optCount > 0 && (idx < 0 || idx >= optCount))
                    {
                        return ValidationFailure.ForField("answerKeyJson", "'correctIndex' is out of range for the provided options.");
                    }
                    break;

                case ExerciseType.TrueFalse:
                    if (!root.TryGetProperty("correct", out var tfProp) || tfProp.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    {
                        return ValidationFailure.ForField("answerKeyJson", "True/False answer key requires a boolean 'correct' field.");
                    }
                    break;

                case ExerciseType.FillInBlank:
                case ExerciseType.Translation:
                    if (!root.TryGetProperty("acceptedAnswers", out var ansProp) || ansProp.ValueKind != JsonValueKind.Array || ansProp.GetArrayLength() == 0)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Answer key requires a non-empty 'acceptedAnswers' array.");
                    }
                    break;

                case ExerciseType.WordOrder:
                    if (!root.TryGetProperty("orderedTokens", out var tokProp) || tokProp.ValueKind != JsonValueKind.Array || tokProp.GetArrayLength() < 2)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Word-order answer key requires 'orderedTokens' with at least 2 tokens.");
                    }
                    break;

                case ExerciseType.Matching:
                    if (!root.TryGetProperty("pairs", out var pairsProp) || pairsProp.ValueKind != JsonValueKind.Array || pairsProp.GetArrayLength() < 2)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Matching answer key requires 'pairs' with at least 2 pairs.");
                    }
                    break;

                case ExerciseType.Conjugation:
                    if (!root.TryGetProperty("rows", out var rowsProp) || rowsProp.ValueKind != JsonValueKind.Array || rowsProp.GetArrayLength() == 0)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Conjugation answer key requires a non-empty 'rows' array.");
                    }
                    break;

                case ExerciseType.Dictation:
                    var hasDictAnswers = root.TryGetProperty("acceptedAnswers", out var dictAns) && dictAns.ValueKind == JsonValueKind.Array && dictAns.GetArrayLength() > 0;
                    var hasAudioText = root.TryGetProperty("audioText", out var audioProp) && audioProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(audioProp.GetString());
                    if (!hasDictAnswers && !hasAudioText)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Dictation answer key requires 'acceptedAnswers' or 'audioText'.");
                    }
                    break;

                case ExerciseType.ReadingComprehension:
                    if (!root.TryGetProperty("questions", out var qProp) || qProp.ValueKind != JsonValueKind.Array || qProp.GetArrayLength() == 0)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Reading comprehension answer key requires a non-empty 'questions' array.");
                    }
                    break;

                case ExerciseType.ErrorCorrection:
                    if (!root.TryGetProperty("acceptedAnswers", out var errAns) || errAns.ValueKind != JsonValueKind.Array || errAns.GetArrayLength() == 0)
                    {
                        return ValidationFailure.ForField("answerKeyJson", "Error correction answer key requires a non-empty 'acceptedAnswers' array.");
                    }
                    break;

                case ExerciseType.FreeWriting:
                case ExerciseType.RoleplayPrompt:
                case ExerciseType.SpokenResponse:
                    // Open-ended AI-graded exercises only require a valid JSON rubric/key object.
                    break;
            }
        }
        catch (JsonException)
        {
            return ValidationFailure.ForField("answerKeyJson", "Answer key must be valid JSON.");
        }

        return null;
    }

    internal static AdminExerciseDto MapAdminDto(Exercise e) =>
        new(
            e.Id,
            e.TargetLanguage.Value,
            e.InstructionLocale,
            e.LevelScale,
            e.LevelCode,
            e.Type,
            e.Difficulty,
            e.AccentPolicy,
            e.Direction,
            e.Topic,
            e.Prompt,
            e.Hint,
            e.Explanation,
            e.PayloadJson,
            e.AnswerKeyJson,
            e.Status,
            e.Version,
            e.Options.OrderBy(o => o.Position).Select(o => o.Text).ToArray(),
            e.LessonLinks.Select(l => l.LessonId).ToArray(),
            e.CreatedAtUtc,
            e.UpdatedAtUtc ?? e.CreatedAtUtc);
}
