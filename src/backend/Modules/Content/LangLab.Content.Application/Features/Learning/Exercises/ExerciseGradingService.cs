using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Content.Application.Features.Learning.Exercises;

/// <summary>
/// Server-side strategy-dispatched grading engine (#23 [L04]) backed by <see cref="IExerciseGradingStrategy"/>
/// and <see cref="LanguageNormalizerRegistry"/> (#112 [ML03]).
/// Implements partial scoring (correct_items / total_items rounded to 0.1) and 25% hint penalty.
/// </summary>
public sealed class ExerciseGradingService
{
    private readonly Dictionary<ExerciseType, IExerciseGradingStrategy> _strategies;

    [ActivatorUtilitiesConstructor]
    public ExerciseGradingService(IEnumerable<IExerciseGradingStrategy> strategies)
    {
        ArgumentNullException.ThrowIfNull(strategies);
        _strategies = strategies.ToDictionary(s => s.ExerciseType);
    }

    public ExerciseGradingService(LanguageNormalizerRegistry normalizerRegistry)
        : this(CreateDefaultStrategies(normalizerRegistry))
    {
    }

    public Outcome<GradeResultDto> Grade(
        ExerciseType type,
        string targetLanguage,
        AccentPolicy accentPolicy,
        TranslationDirection? direction,
        string answerKeyJson,
        string explanation,
        JsonElement submittedAnswer,
        bool usedHint)
    {
        if (submittedAnswer.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
        {
            return (DomainFailure)ValidationFailure.ForField("answer", "Answer payload is required.");
        }

        if (!_strategies.TryGetValue(type, out var strategy))
        {
            return (DomainFailure)ValidationFailure.ForField("type", $"Unsupported deterministic exercise type '{type}'.");
        }

        using var keyDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(answerKeyJson) ? "{}" : answerKeyJson);
        var context = new ExerciseGradingContext(
            targetLanguage,
            accentPolicy,
            direction,
            keyDoc.RootElement,
            submittedAnswer,
            explanation,
            usedHint);

        return strategy.Grade(context);
    }

    private static IExerciseGradingStrategy[] CreateDefaultStrategies(LanguageNormalizerRegistry normalizerRegistry) =>
    [
        new MultipleChoiceGradingStrategy(),
        new TrueFalseGradingStrategy(),
        new ReadingComprehensionGradingStrategy(),
        new FillInBlankGradingStrategy(normalizerRegistry),
        new TranslationGradingStrategy(normalizerRegistry),
        new DictationGradingStrategy(normalizerRegistry),
        new ErrorCorrectionGradingStrategy(normalizerRegistry),
        new WordOrderGradingStrategy(normalizerRegistry),
        new MatchingGradingStrategy(normalizerRegistry),
        new ConjugationGradingStrategy(normalizerRegistry)
    ];
}
