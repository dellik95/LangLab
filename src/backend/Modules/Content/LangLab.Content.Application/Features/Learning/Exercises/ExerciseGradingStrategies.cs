using System.Text.Json;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed record ExerciseGradingContext(
    string TargetLanguage,
    AccentPolicy AccentPolicy,
    TranslationDirection? Direction,
    JsonElement KeyRoot,
    JsonElement SubmittedAnswer,
    string Explanation,
    bool UsedHint);

public interface IExerciseGradingStrategy
{
    ExerciseType ExerciseType { get; }
    Outcome<GradeResultDto> Grade(ExerciseGradingContext context);
}

public sealed class MultipleChoiceGradingStrategy : IExerciseGradingStrategy
{
    public ExerciseType ExerciseType => ExerciseType.MultipleChoice;
    public Outcome<GradeResultDto> Grade(ExerciseGradingContext context) =>
        ChoiceGrading.GradeMultipleChoice(context.KeyRoot, context.SubmittedAnswer, context.Explanation, context.UsedHint);
}

public sealed class TrueFalseGradingStrategy : IExerciseGradingStrategy
{
    public ExerciseType ExerciseType => ExerciseType.TrueFalse;
    public Outcome<GradeResultDto> Grade(ExerciseGradingContext context) =>
        ChoiceGrading.GradeTrueFalse(context.KeyRoot, context.SubmittedAnswer, context.Explanation, context.UsedHint);
}

public sealed class ReadingComprehensionGradingStrategy : IExerciseGradingStrategy
{
    public ExerciseType ExerciseType => ExerciseType.ReadingComprehension;
    public Outcome<GradeResultDto> Grade(ExerciseGradingContext context) =>
        ChoiceGrading.GradeReadingComprehension(context.KeyRoot, context.SubmittedAnswer, context.Explanation, context.UsedHint);
}

public sealed class FillInBlankGradingStrategy(LanguageNormalizerRegistry normalizerRegistry) : IExerciseGradingStrategy
{
    public ExerciseType ExerciseType => ExerciseType.FillInBlank;
    public Outcome<GradeResultDto> Grade(ExerciseGradingContext context) =>
        TextGrading.GradeFillInBlank(
            normalizerRegistry, context.KeyRoot, context.SubmittedAnswer,
            context.TargetLanguage, context.AccentPolicy, context.Explanation, context.UsedHint);
}

public sealed class TranslationGradingStrategy(LanguageNormalizerRegistry normalizerRegistry) : IExerciseGradingStrategy
{
    public ExerciseType ExerciseType => ExerciseType.Translation;
    public Outcome<GradeResultDto> Grade(ExerciseGradingContext context) =>
        TextGrading.GradeTranslation(
            normalizerRegistry, context.KeyRoot, context.SubmittedAnswer,
            context.TargetLanguage, context.AccentPolicy, context.Direction, context.Explanation, context.UsedHint);
}

public sealed class DictationGradingStrategy(LanguageNormalizerRegistry normalizerRegistry) : IExerciseGradingStrategy
{
    public ExerciseType ExerciseType => ExerciseType.Dictation;
    public Outcome<GradeResultDto> Grade(ExerciseGradingContext context) =>
        TextGrading.GradeDictation(
            normalizerRegistry, context.KeyRoot, context.SubmittedAnswer,
            context.TargetLanguage, context.AccentPolicy, context.Explanation, context.UsedHint);
}

public sealed class ErrorCorrectionGradingStrategy(LanguageNormalizerRegistry normalizerRegistry) : IExerciseGradingStrategy
{
    public ExerciseType ExerciseType => ExerciseType.ErrorCorrection;
    public Outcome<GradeResultDto> Grade(ExerciseGradingContext context) =>
        TextGrading.GradeErrorCorrection(
            normalizerRegistry, context.KeyRoot, context.SubmittedAnswer,
            context.TargetLanguage, context.AccentPolicy, context.Explanation, context.UsedHint);
}

public sealed class WordOrderGradingStrategy(LanguageNormalizerRegistry normalizerRegistry) : IExerciseGradingStrategy
{
    public ExerciseType ExerciseType => ExerciseType.WordOrder;
    public Outcome<GradeResultDto> Grade(ExerciseGradingContext context) =>
        ArrangementGrading.GradeWordOrder(
            normalizerRegistry, context.KeyRoot, context.SubmittedAnswer,
            context.TargetLanguage, context.AccentPolicy, context.Explanation, context.UsedHint);
}

public sealed class MatchingGradingStrategy(LanguageNormalizerRegistry normalizerRegistry) : IExerciseGradingStrategy
{
    public ExerciseType ExerciseType => ExerciseType.Matching;
    public Outcome<GradeResultDto> Grade(ExerciseGradingContext context) =>
        ArrangementGrading.GradeMatching(
            normalizerRegistry, context.KeyRoot, context.SubmittedAnswer,
            context.TargetLanguage, context.AccentPolicy, context.Explanation, context.UsedHint);
}

public sealed class ConjugationGradingStrategy(LanguageNormalizerRegistry normalizerRegistry) : IExerciseGradingStrategy
{
    public ExerciseType ExerciseType => ExerciseType.Conjugation;
    public Outcome<GradeResultDto> Grade(ExerciseGradingContext context) =>
        ArrangementGrading.GradeConjugation(
            normalizerRegistry, context.KeyRoot, context.SubmittedAnswer,
            context.TargetLanguage, context.AccentPolicy, context.Explanation, context.UsedHint);
}
