using System.Text.Json;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.ExerciseGenerator;

internal static class ExerciseGeneratorRules
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public static bool ValidateGeneratedSet(ExerciseGeneratorAgentOutput output, int expectedCount, string requestedType)
    {
        if (output.Exercises is null || output.Exercises.Count != expectedCount)
        {
            return false;
        }

        var enforceSingleType = !string.Equals(requestedType, "Mixed", StringComparison.OrdinalIgnoreCase);
        var choices = new List<(string Prompt, HashSet<string> Options)>();

        foreach (var item in output.Exercises)
        {
            if (item is null) return false;
            var canonicalType = CanonicalizeTypeName(item.ExerciseType ?? string.Empty);
            if (enforceSingleType && !string.Equals(canonicalType, requestedType, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!TryNormalizeExercise(Guid.Empty, 1, "topic", item, "ai:check", out _))
            {
                return false;
            }

            if (canonicalType == "MultipleChoice")
            {
                var prompt = item.Prompt.Trim();
                var options = item.Options!.Select(o => o.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (choices.Any(previous => string.Equals(previous.Prompt, prompt, StringComparison.OrdinalIgnoreCase)
                    && previous.Options.SetEquals(options)))
                    return false;

                choices.Add((prompt, options));
            }
        }

        return true;
    }

    internal static bool TryNormalizeExercise(
        Guid jobId,
        int position,
        string fallbackTopic,
        GeneratedExerciseItemOutput item,
        string attribution,
        out GeneratedExercise entity)
    {
        entity = null!;

        if (string.IsNullOrWhiteSpace(item.Prompt) || string.IsNullOrWhiteSpace(item.Explanation))
        {
            return false;
        }

        var canonicalType = CanonicalizeTypeName(item.ExerciseType ?? string.Empty);
        var difficulty = NormalizeDifficulty(item.Difficulty);
        string payloadJson;
        string answerKeyJson;
        string? direction = null;

        switch (canonicalType)
        {
            case "MultipleChoice":
                {
                    // Removing an option can silently move a valid answer index to the wrong choice.
                    var options = item.Options?.Select(o => o?.Trim() ?? string.Empty).ToArray() ?? [];
                    if (options.Length is < 3 or > 5 || options.Any(string.IsNullOrEmpty) ||
                        options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Length ||
                        item.CorrectIndex is null ||
                        item.CorrectIndex < 0 ||
                        item.CorrectIndex >= options.Length)
                    {
                        return false;
                    }

                    payloadJson = JsonSerializer.Serialize(new { options }, JsonOptions);
                    answerKeyJson = JsonSerializer.Serialize(
                        new { correctIndex = item.CorrectIndex.Value, correctText = options[item.CorrectIndex.Value] },
                        JsonOptions);
                    break;
                }

            case "FillInBlank":
                {
                    var sentence = item.Sentence?.Trim() ?? string.Empty;
                    if (item.AcceptedBlanks?.Any(slot => slot is null) == true) return false;
                    var blanks = item.AcceptedBlanks?
                        .Select(slot => slot
                            .Select(v => v?.Trim() ?? string.Empty)
                            .Where(v => v.Length > 0)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToArray())
                        .Where(slot => slot.Length > 0)
                        .ToArray() ?? [];

                    if (string.IsNullOrWhiteSpace(sentence) || blanks.Length == 0)
                    {
                        return false;
                    }

                    payloadJson = JsonSerializer.Serialize(new { sentence, blankCount = blanks.Length }, JsonOptions);
                    answerKeyJson = JsonSerializer.Serialize(new { acceptedAnswers = blanks }, JsonOptions);
                    break;
                }

            case "TrueFalse":
                {
                    var statement = item.Statement?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(statement) || item.CorrectBool is null)
                    {
                        return false;
                    }

                    payloadJson = JsonSerializer.Serialize(new { statement }, JsonOptions);
                    answerKeyJson = JsonSerializer.Serialize(new { correct = item.CorrectBool.Value }, JsonOptions);
                    break;
                }

            case "Translation":
                {
                    var sourceText = item.SourceText?.Trim() ?? string.Empty;
                    var accepted = item.AcceptedTranslations?
                        .Select(a => a?.Trim() ?? string.Empty)
                        .Where(a => a.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToArray() ?? [];

                    if (string.IsNullOrWhiteSpace(sourceText) || accepted.Length == 0)
                    {
                        return false;
                    }

                    direction = string.Equals(item.Direction, "TargetToInstruction", StringComparison.OrdinalIgnoreCase)
                        ? "TargetToInstruction"
                        : "InstructionToTarget";

                    payloadJson = JsonSerializer.Serialize(new { sourceText, direction }, JsonOptions);
                    answerKeyJson = JsonSerializer.Serialize(new { acceptedAnswers = accepted }, JsonOptions);
                    break;
                }

            case "WordOrder":
                {
                    var orderedTokens = item.OrderedTokens?
                        .Select(t => t?.Trim() ?? string.Empty)
                        .Where(t => t.Length > 0)
                        .ToArray() ?? [];

                    if (orderedTokens.Length < 2)
                    {
                        return false;
                    }

                    var shuffled = item.ShuffledTokens?
                        .Select(t => t?.Trim() ?? string.Empty)
                        .Where(t => t.Length > 0)
                        .ToArray();

                    if (shuffled is null || shuffled.Length != orderedTokens.Length ||
                        !orderedTokens.OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
                            .SequenceEqual(shuffled.OrderBy(t => t, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase))
                    {
                        // Deterministic non-trivial shuffle if LLM omitted or misaligned tokens
                        shuffled = orderedTokens.Reverse().ToArray();
                    }

                    payloadJson = JsonSerializer.Serialize(new { tokens = shuffled }, JsonOptions);
                    answerKeyJson = JsonSerializer.Serialize(new { orderedTokens }, JsonOptions);
                    break;
                }

            default:
                return false;
        }

        entity = GeneratedExercise.Create(
            jobId,
            position,
            canonicalType,
            difficulty,
            accentPolicy: "Lenient",
            direction,
            fallbackTopic,
            item.Prompt,
            item.Hint,
            item.Explanation,
            payloadJson,
            answerKeyJson,
            attribution);
        return true;
    }

    internal static string CanonicalizeTypeName(string raw) =>
        raw.Trim().ToLowerInvariant() switch
        {
            "mixed" => "Mixed",
            "multiplechoice" or "multiple_choice" or "mcq" => "MultipleChoice",
            "fillinblank" or "fill_in_blank" or "fib" => "FillInBlank",
            "truefalse" or "true_false" or "tf" => "TrueFalse",
            "translation" => "Translation",
            "wordorder" or "word_order" => "WordOrder",
            _ => raw.Trim()
        };

    internal static string NormalizeDifficulty(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "easy" => "Easy",
            "hard" => "Hard",
            _ => "Medium"
        };

    internal static ExerciseSetSummaryDto MapSummary(GenerationJob j) =>
        new(
            j.Id,
            j.TargetLanguage,
            j.InstructionLocale,
            j.LevelCode,
            j.Topic,
            j.ExerciseType,
            j.RequestedCount,
            j.Exercises.Count,
            j.Status.ToString(),
            j.StartedSessionId,
            j.PromptVersion,
            j.Model,
            j.TraceId,
            j.CreatedAtUtc);

    internal static ExerciseSetDetailDto MapDetail(GenerationJob j)
    {
        var previews = j.Exercises
            .OrderBy(e => e.Position)
            .Select(e =>
            {
                using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(e.PayloadJson) ? "{}" : e.PayloadJson);
                return new GeneratedExercisePreviewDto(
                    e.Id,
                    e.Position,
                    e.ExerciseType,
                    e.Difficulty,
                    e.AccentPolicy,
                    e.Topic,
                    e.Prompt,
                    !string.IsNullOrWhiteSpace(e.Hint),
                    doc.RootElement.Clone(),
                    e.AiAuthorAttribution,
                    e.ReviewStatus.ToString());
            })
            .ToArray();

        return new ExerciseSetDetailDto(MapSummary(j), previews);
    }
}
