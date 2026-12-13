using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class Exercise : AuditableAggregateRoot<Guid>, ILanguageScoped
{
    private readonly List<ExerciseOption> _options = [];
    private readonly List<LessonExercise> _lessonLinks = [];

    private Exercise() { }

    public LanguageCode TargetLanguage { get; private set; }
    public string InstructionLocale { get; private set; } = DefaultLocales.Ukrainian;
    public string LevelScale { get; private set; } = DefaultLocales.CefrScale;
    public string LevelCode { get; private set; } = "A1";
    public ExerciseType Type { get; private set; }
    public ExerciseDifficulty Difficulty { get; private set; } = ExerciseDifficulty.Easy;
    public AccentPolicy AccentPolicy { get; private set; } = AccentPolicy.Lenient;
    public TranslationDirection? Direction { get; private set; }
    public string Topic { get; private set; } = string.Empty;
    public string Prompt { get; private set; } = string.Empty;
    public string? Hint { get; private set; }
    public string Explanation { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public string AnswerKeyJson { get; private set; } = "{}";
    public PublicationStatus Status { get; private set; } = PublicationStatus.Published;
    public string? SourceKey { get; private set; }
    public int Version { get; private set; } = 1;

    public IReadOnlyCollection<ExerciseOption> Options => _options.AsReadOnly();
    public IReadOnlyCollection<LessonExercise> LessonLinks => _lessonLinks.AsReadOnly();

    public static Outcome<Exercise> Create(
        LanguageCode targetLanguage,
        string instructionLocale,
        Level level,
        ExerciseType type,
        ExerciseDifficulty difficulty,
        AccentPolicy accentPolicy,
        string topic,
        string prompt,
        string? hint,
        string explanation,
        string payloadJson,
        string answerKeyJson,
        PublicationStatus status = PublicationStatus.Published,
        TranslationDirection? direction = null,
        string? sourceKey = null,
        IEnumerable<string>? options = null)
    {
        var trimmedPrompt = prompt?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedPrompt) || trimmedPrompt.Length > ExerciseLimits.PromptMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "prompt",
                $"Prompt is required and must be at most {ExerciseLimits.PromptMaxLength} characters.");
        }

        var optionList = options?.Select(o => o.Trim()).Where(o => o.Length > 0).ToArray() ?? [];
        if (type == ExerciseType.MultipleChoice &&
            (optionList.Length < ExerciseLimits.MinOptionsCount || optionList.Length > ExerciseLimits.MaxOptionsCount))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "options",
                $"Multiple choice exercises must have between {ExerciseLimits.MinOptionsCount} and {ExerciseLimits.MaxOptionsCount} options.");
        }

        var exercise = new Exercise
        {
            Id = Guid.CreateVersion7(),
            TargetLanguage = targetLanguage,
            InstructionLocale = string.IsNullOrWhiteSpace(instructionLocale) ? DefaultLocales.Ukrainian : instructionLocale.Trim(),
            LevelScale = level.Scale,
            LevelCode = level.Code,
            Type = type,
            Difficulty = difficulty,
            AccentPolicy = accentPolicy,
            Direction = direction,
            Topic = (topic ?? string.Empty).Trim().Length > ExerciseLimits.TopicMaxLength
                ? topic!.Trim()[..ExerciseLimits.TopicMaxLength]
                : (topic ?? string.Empty).Trim(),
            Prompt = trimmedPrompt,
            Hint = string.IsNullOrWhiteSpace(hint) ? null : hint.Trim(),
            Explanation = (explanation ?? string.Empty).Trim(),
            PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson,
            AnswerKeyJson = string.IsNullOrWhiteSpace(answerKeyJson) ? "{}" : answerKeyJson,
            Status = status,
            SourceKey = string.IsNullOrWhiteSpace(sourceKey) ? null : sourceKey.Trim(),
            Version = 1
        };

        for (var i = 0; i < optionList.Length; i++)
        {
            exercise._options.Add(ExerciseOption.Create(exercise.Id, optionList[i], i + 1));
        }

        return exercise;
    }

    public CommandOutcome Update(
        Level level,
        ExerciseType type,
        ExerciseDifficulty difficulty,
        AccentPolicy accentPolicy,
        string topic,
        string prompt,
        string? hint,
        string explanation,
        string payloadJson,
        string answerKeyJson,
        PublicationStatus status,
        int expectedVersion,
        TranslationDirection? direction = null,
        IEnumerable<string>? options = null)
    {
        if (Version != expectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.ExerciseVersionConflict,
                "Exercise has been modified by another user.");
        }

        var trimmedPrompt = prompt?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedPrompt) || trimmedPrompt.Length > ExerciseLimits.PromptMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "prompt",
                $"Prompt is required and must be at most {ExerciseLimits.PromptMaxLength} characters.");
        }

        var optionList = options?.Select(o => o.Trim()).Where(o => o.Length > 0).ToArray() ?? [];
        if (type == ExerciseType.MultipleChoice &&
            (optionList.Length < ExerciseLimits.MinOptionsCount || optionList.Length > ExerciseLimits.MaxOptionsCount))
        {
            return (DomainFailure)ValidationFailure.ForField(
                "options",
                $"Multiple choice exercises must have between {ExerciseLimits.MinOptionsCount} and {ExerciseLimits.MaxOptionsCount} options.");
        }

        LevelScale = level.Scale;
        LevelCode = level.Code;
        Type = type;
        Difficulty = difficulty;
        AccentPolicy = accentPolicy;
        Direction = direction;
        Topic = (topic ?? string.Empty).Trim();
        Prompt = trimmedPrompt;
        Hint = string.IsNullOrWhiteSpace(hint) ? null : hint.Trim();
        Explanation = (explanation ?? string.Empty).Trim();
        PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson;
        AnswerKeyJson = string.IsNullOrWhiteSpace(answerKeyJson) ? "{}" : answerKeyJson;
        Status = status;

        _options.Clear();
        for (var i = 0; i < optionList.Length; i++)
        {
            _options.Add(ExerciseOption.Create(Id, optionList[i], i + 1));
        }

        Version++;
        return Success.Value;
    }
}
