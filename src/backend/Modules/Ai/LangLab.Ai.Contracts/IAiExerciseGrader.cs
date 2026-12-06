namespace LangLab.Ai.Contracts;

public sealed record AiExerciseGradeRequest(
    Guid UserId,
    string ExerciseType,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string Prompt,
    string PayloadJson,
    string AnswerKeyJson,
    string SubmittedAnswerJson,
    bool UsedHint,
    string TraceId);

public sealed record AiRubricCriterionDto(
    string Name,
    double Score,
    double MaxScore,
    string Comment);

public sealed record AiExerciseGradeResult(
    bool IsCorrect,
    double Score,
    double MaxScore,
    string GradeStatus,
    string CanonicalAnswer,
    string Explanation,
    string? RubricSummary,
    IReadOnlyList<string> Suggestions,
    IReadOnlyList<AiRubricCriterionDto> RubricFeedback,
    string? Transcript);

/// <summary>
/// Cross-module contract allowing Content Practice Sessions (#121 [L06b]) to evaluate
/// open-ended AI-graded exercise types (FreeWriting, RoleplayPrompt, SpokenResponse)
/// while keeping strict module isolation between Content and AI.
/// </summary>
public interface IAiExerciseGrader
{
    Task<AiExerciseGradeResult> GradeAsync(
        AiExerciseGradeRequest request,
        CancellationToken cancellationToken = default);
}
