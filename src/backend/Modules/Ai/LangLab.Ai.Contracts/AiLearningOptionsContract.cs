namespace LangLab.Ai.Contracts;

/// <summary>
/// Public AI learning defaults exposed to other modules (e.g., Content learning options endpoint)
/// without exposing Ai.Domain internals.
/// </summary>
public static class AiLearningOptionsContract
{
    public const string DefaultLevel = "A2";
    public const int ExerciseMinCount = 1;
    public const int ExerciseMaxCount = 10;
    public const int DefaultExerciseCount = 5;

    public static IReadOnlyList<string> TutorModes { get; } = ["practice", "grammar", "conversation", "correction"];
    public static IReadOnlyList<string> WritingTypes { get; } = ["essay", "email", "message", "story"];
    public static IReadOnlyList<string> ExerciseTypes { get; } =
        ["Mixed", "MultipleChoice", "FillInBlank", "TrueFalse", "Translation", "WordOrder"];
}
