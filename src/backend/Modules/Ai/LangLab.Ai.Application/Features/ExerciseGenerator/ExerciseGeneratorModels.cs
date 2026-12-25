
namespace LangLab.Ai.Application.Features.ExerciseGenerator;

public sealed record GeneratedExerciseItemOutput(
    string ExerciseType,
    string Difficulty,
    string Prompt,
    string? Hint,
    string Explanation,
    IReadOnlyList<string>? Options = null,
    int? CorrectIndex = null,
    string? Sentence = null,
    IReadOnlyList<IReadOnlyList<string>>? AcceptedBlanks = null,
    string? Statement = null,
    bool? CorrectBool = null,
    string? SourceText = null,
    string? Direction = null,
    IReadOnlyList<string>? AcceptedTranslations = null,
    IReadOnlyList<string>? OrderedTokens = null,
    IReadOnlyList<string>? ShuffledTokens = null);

public sealed record ExerciseGeneratorAgentOutput(
    IReadOnlyList<GeneratedExerciseItemOutput> Exercises);
