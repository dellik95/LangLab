using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;

namespace LangLab.Content.Application.Features.Learning.Exercises;

/// <summary>
/// Server-side type-dispatched grading engine (#23 [L04]) backed by LanguageNormalizerRegistry (#112 [ML03]).
/// Implements partial scoring (correct_items / total_items rounded to 0.1) and 25% hint penalty.
/// </summary>
public sealed class ExerciseGradingService(LanguageNormalizerRegistry normalizerRegistry)
{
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

        using var keyDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(answerKeyJson) ? "{}" : answerKeyJson);
        var keyRoot = keyDoc.RootElement;

        return type switch
        {
            ExerciseType.MultipleChoice => ChoiceGrading.GradeMultipleChoice(keyRoot, submittedAnswer, explanation, usedHint),
            ExerciseType.TrueFalse => ChoiceGrading.GradeTrueFalse(keyRoot, submittedAnswer, explanation, usedHint),
            ExerciseType.FillInBlank => TextGrading.GradeFillInBlank(normalizerRegistry, keyRoot, submittedAnswer, targetLanguage, accentPolicy, explanation, usedHint),
            ExerciseType.Translation => TextGrading.GradeTranslation(normalizerRegistry, keyRoot, submittedAnswer, targetLanguage, accentPolicy, direction, explanation, usedHint),
            ExerciseType.WordOrder => ArrangementGrading.GradeWordOrder(normalizerRegistry, keyRoot, submittedAnswer, targetLanguage, accentPolicy, explanation, usedHint),
            ExerciseType.Matching => ArrangementGrading.GradeMatching(normalizerRegistry, keyRoot, submittedAnswer, targetLanguage, accentPolicy, explanation, usedHint),
            ExerciseType.Conjugation => ArrangementGrading.GradeConjugation(normalizerRegistry, keyRoot, submittedAnswer, targetLanguage, accentPolicy, explanation, usedHint),
            ExerciseType.Dictation => TextGrading.GradeDictation(normalizerRegistry, keyRoot, submittedAnswer, targetLanguage, accentPolicy, explanation, usedHint),
            ExerciseType.ReadingComprehension => ChoiceGrading.GradeReadingComprehension(keyRoot, submittedAnswer, explanation, usedHint),
            ExerciseType.ErrorCorrection => TextGrading.GradeErrorCorrection(normalizerRegistry, keyRoot, submittedAnswer, targetLanguage, accentPolicy, explanation, usedHint),
            _ => (DomainFailure)ValidationFailure.ForField("type", $"Unsupported deterministic exercise type '{type}'.")
        };
    }
}
