using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.ExerciseGenerator.ExerciseGeneratorRules;

namespace LangLab.Ai.Application.ExerciseGenerator;

internal sealed record ExerciseGenerationRequest(string RequestId, string TargetLanguage, string InstructionLocale,
    string LevelCode, string Topic, string ExerciseType, int Count)
{
    private const string DefaultLevel = "A2";
    private const string Mixed = "Mixed";
    private static readonly HashSet<string> SupportedLevels = new(StringComparer.OrdinalIgnoreCase)
    {
        "A1", "A2", "B1", "B2", "C1", "C2"
    };

    private static readonly HashSet<string> SupportedTargetLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        DefaultLocales.Spanish
    };

    private static readonly HashSet<string> SupportedRequestTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        Mixed,
        "MultipleChoice",
        "FillInBlank",
        "TrueFalse",
        "Translation",
        "WordOrder"
    };

    internal static Outcome<ExerciseGenerationRequest> Normalize(GenerateExerciseSetRequest request)
    {
        var topic = (request.Topic ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(topic))
        {
            return (DomainFailure)ValidationFailure.ForField("topic", "Topic is required.", AiErrorCodes.TextRequired);
        }

        if (topic.Length > AiLimits.ExerciseTopicMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "topic",
                $"Topic must not exceed {AiLimits.ExerciseTopicMaxLength} characters.",
                AiErrorCodes.TextTooLong);
        }

        var count = request.Count;
        if (count < AiLimits.ExerciseMinCount || count > AiLimits.ExerciseMaxCount)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "count",
                $"Count must be between {AiLimits.ExerciseMinCount} and {AiLimits.ExerciseMaxCount}.");
        }

        var targetLang = string.IsNullOrWhiteSpace(request.TargetLanguage)
            ? DefaultLocales.Spanish
            : request.TargetLanguage.Trim().ToLowerInvariant();
        if (!SupportedTargetLanguages.Contains(targetLang))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "targetLanguage",
                $"Unsupported target language '{targetLang}'.",
                AiErrorCodes.InvalidLanguagePair);
        }

        var instructionLocale = string.Equals(request.InstructionLocale, DefaultLocales.English, StringComparison.OrdinalIgnoreCase)
            ? DefaultLocales.English
            : DefaultLocales.Ukrainian;

        var levelCode = string.IsNullOrWhiteSpace(request.LevelCode)
            ? DefaultLevel
            : request.LevelCode.Trim().ToUpperInvariant();
        if (!SupportedLevels.Contains(levelCode))
        {
            return (DomainFailure)ValidationFailure.ForField("levelCode", $"Unsupported CEFR level '{levelCode}'.");
        }

        var requestedType = string.IsNullOrWhiteSpace(request.ExerciseType)
            ? Mixed
            : CanonicalizeTypeName(request.ExerciseType.Trim());
        if (!SupportedRequestTypes.Contains(requestedType))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "exerciseType",
                $"Unsupported exercise type '{request.ExerciseType}'.");
        }

        var requestId = string.IsNullOrWhiteSpace(request.RequestId)
            ? Guid.NewGuid().ToString("N")
            : request.RequestId.Trim();
        if (requestId.Length > AiLimits.RequestIdMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField("requestId", "Request id is too long.");
        }

        return new ExerciseGenerationRequest(requestId, targetLang, instructionLocale, levelCode, topic, requestedType, count);
    }

    internal GenerationJob Start(Guid userId, DateTimeOffset now) =>
        GenerationJob.Create(userId, RequestId, TargetLanguage, InstructionLocale, LevelCode, Topic, ExerciseType, Count, now);

    internal Outcome<ExerciseSetDetailDto> Replay(GenerationJob? existing)
    {
        if (existing is null || existing.Topic != Topic || existing.RequestedCount != Count ||
            existing.LevelCode != LevelCode || existing.TargetLanguage != TargetLanguage ||
            existing.InstructionLocale != InstructionLocale || existing.ExerciseType != ExerciseType)
            return (DomainFailure)new ConflictFailure(AiErrorCodes.RequestConflict, "This request id has different inputs.");

        if (existing.Status == GenerationJobStatus.Completed) return MapDetail(existing);
        return (DomainFailure)new ConflictFailure(AiErrorCodes.GenerationExists,
            $"Generation is {existing.Status}. Use a new request id for a new attempt.");
    }
}
