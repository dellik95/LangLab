using System.Text.Json;

namespace LangLab.Ai.Contracts;

public sealed record GenerateExerciseSetRequest(
    string Topic,
    string? TargetLanguage = null,
    string? InstructionLocale = null,
    string? LevelCode = null,
    string? ExerciseType = null,
    int Count = 5,
    string? RequestId = null);

/// <summary>
/// Student-safe preview of a generated exercise. NEVER includes AnswerKeyJson or canonical answers!
/// </summary>
public sealed record GeneratedExercisePreviewDto(
    Guid Id,
    int Position,
    string ExerciseType,
    string Difficulty,
    string AccentPolicy,
    string Topic,
    string Prompt,
    bool HasHint,
    JsonElement Payload,
    string AiAuthorAttribution,
    string ReviewStatus);

public sealed record ExerciseSetSummaryDto(
    Guid Id,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string Topic,
    string ExerciseType,
    int RequestedCount,
    int ValidatedCount,
    string Status,
    Guid? StartedSessionId,
    string? PromptVersion,
    string? Model,
    string? TraceId,
    DateTimeOffset CreatedAtUtc);

public sealed record ExerciseSetDetailDto(
    ExerciseSetSummaryDto Job,
    IReadOnlyList<GeneratedExercisePreviewDto> Exercises);

public sealed record StartExerciseSetRequest(
    string? StartRequestKey = null);

public sealed record StartExerciseSetResponse(
    Guid JobId,
    Guid SessionId,
    int ItemCount,
    bool ReusedExistingSession);
