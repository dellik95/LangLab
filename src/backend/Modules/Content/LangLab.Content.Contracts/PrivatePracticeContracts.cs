namespace LangLab.Content.Contracts;

public sealed record PrivateExerciseItemSpec(
    Guid ExerciseId,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string ExerciseType,
    string Difficulty,
    string AccentPolicy,
    string? Direction,
    string Topic,
    string Prompt,
    string? Hint,
    string Explanation,
    string PayloadJson,
    string AnswerKeyJson);

public sealed record StartPrivatePracticeSessionCommand(
    Guid UserId,
    string TargetLanguage,
    string Mode,
    IReadOnlyList<PrivateExerciseItemSpec> Items,
    Guid SessionId);

public interface IPrivatePracticeSessionLauncher
{
    Task<Guid> StartPrivateSessionAsync(
        StartPrivatePracticeSessionCommand command,
        CancellationToken cancellationToken = default);
}
