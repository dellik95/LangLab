
using System.ComponentModel;

namespace LangLab.Ai.Application.Features.ExerciseGenerator;

public sealed record GeneratedExerciseItemOutput(
    [property: Description("One of: MultipleChoice, FillInBlank, TrueFalse, Translation, WordOrder.")]
    string ExerciseType,
    [property: Description("One of: Easy, Medium, Hard.")]
    string Difficulty,
    [property: Description("Student-facing prompt written in instructionLocale.")]
    string Prompt,
    [property: Description("Helpful hint written in instructionLocale.")]
    string? Hint,
    [property: Description("Clear answer explanation written in instructionLocale.")]
    string Explanation,
    [property: Description("For MultipleChoice: exactly 4 distinct answer options.")]
    IReadOnlyList<string>? Options = null,
    [property: Description("For MultipleChoice: 0-based index (0..3) of the correct option.")]
    int? CorrectIndex = null,
    [property: Description("For FillInBlank: targetLanguage sentence containing '___' for the blank.")]
    string? Sentence = null,
    [property: Description("For FillInBlank: list of accepted answers per blank, e.g. [[\"hablo\"]].")]
    IReadOnlyList<IReadOnlyList<string>>? AcceptedBlanks = null,
    [property: Description("For TrueFalse: statement to evaluate in instructionLocale.")]
    string? Statement = null,
    [property: Description("For TrueFalse: whether the statement is true or false.")]
    bool? CorrectBool = null,
    [property: Description("For Translation: source sentence to translate.")]
    string? SourceText = null,
    [property: Description("For Translation: InstructionToTarget or TargetToInstruction.")]
    string? Direction = null,
    [property: Description("For Translation: non-empty list of accepted translations.")]
    IReadOnlyList<string>? AcceptedTranslations = null,
    [property: Description("For WordOrder: 3..8 targetLanguage tokens in correct sentence order.")]
    IReadOnlyList<string>? OrderedTokens = null,
    [property: Description("For WordOrder: the exact same tokens shuffled.")]
    IReadOnlyList<string>? ShuffledTokens = null);

public sealed record ExerciseGeneratorAgentOutput(
    [property: Description("Generated exercises matching the requested count and types.")]
    IReadOnlyList<GeneratedExerciseItemOutput> Exercises);
