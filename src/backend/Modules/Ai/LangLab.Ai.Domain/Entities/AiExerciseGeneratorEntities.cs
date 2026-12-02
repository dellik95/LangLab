using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

/// <summary>
/// Tracks an AI personal exercise generation job (#41 [A04]).
/// Validated exercises remain private to the student unless submitted through editorial review.
/// </summary>
public sealed class GenerationJob : Entity<Guid>
{
    private readonly List<GeneratedExercise> _exercises = [];

    private GenerationJob() { }

    public Guid UserId { get; private set; }
    public string RequestId { get; private set; } = string.Empty;
    public string TargetLanguage { get; private set; } = "es";
    public string InstructionLocale { get; private set; } = "uk";
    public string LevelCode { get; private set; } = "A2";
    public string Topic { get; private set; } = string.Empty;
    public string ExerciseType { get; private set; } = "Mixed";
    public int RequestedCount { get; private set; }
    public GenerationJobStatus Status { get; private set; } = GenerationJobStatus.Pending;
    public string? PromptVersion { get; private set; }
    public string? Model { get; private set; }
    public string? TraceId { get; private set; }
    public string? ErrorCode { get; private set; }
    public Guid? StartedSessionId { get; private set; }
    public string? StartRequestKey { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public IReadOnlyCollection<GeneratedExercise> Exercises => _exercises.AsReadOnly();

    public static GenerationJob Create(
        Guid userId,
        string requestId,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        string topic,
        string exerciseType,
        int requestedCount,
        DateTimeOffset nowUtc) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            RequestId = requestId.Trim(),
            TargetLanguage = targetLanguage.Trim().ToLowerInvariant(),
            InstructionLocale = instructionLocale.Trim().ToLowerInvariant(),
            LevelCode = levelCode.Trim().ToUpperInvariant(),
            Topic = topic.Trim(),
            ExerciseType = exerciseType.Trim(),
            RequestedCount = requestedCount,
            Status = GenerationJobStatus.Pending,
            CreatedAtUtc = nowUtc
        };

    public void AddExercise(GeneratedExercise exercise)
    {
        _exercises.Add(exercise);
    }

    public void MarkCompleted(string promptVersion, string model, string traceId, DateTimeOffset nowUtc)
    {
        Status = GenerationJobStatus.Completed;
        PromptVersion = promptVersion;
        Model = model;
        TraceId = traceId;
        ErrorCode = null;
        CompletedAtUtc = nowUtc;
    }

    public void MarkValidationFailed(string errorCode, string? promptVersion, string? model, string? traceId, DateTimeOffset nowUtc)
    {
        Status = GenerationJobStatus.ValidationFailed;
        ErrorCode = errorCode;
        PromptVersion = promptVersion;
        Model = model;
        TraceId = traceId;
        CompletedAtUtc = nowUtc;
    }

    public void MarkFailed(string errorCode, string? traceId, DateTimeOffset nowUtc)
    {
        Status = GenerationJobStatus.Failed;
        ErrorCode = errorCode;
        TraceId = traceId;
        CompletedAtUtc = nowUtc;
    }

    public void RecordStartedSession(Guid sessionId, string? startRequestKey)
    {
        StartedSessionId = sessionId;
        if (!string.IsNullOrWhiteSpace(startRequestKey))
        {
            StartRequestKey = startRequestKey.Trim();
        }
    }
}

public sealed class GeneratedExercise : Entity<Guid>
{
    private GeneratedExercise() { }

    public Guid JobId { get; private set; }
    public int Position { get; private set; }
    public string ExerciseType { get; private set; } = "MultipleChoice";
    public string Difficulty { get; private set; } = "Medium";
    public string AccentPolicy { get; private set; } = "Lenient";
    public string? Direction { get; private set; }
    public string Topic { get; private set; } = string.Empty;
    public string Prompt { get; private set; } = string.Empty;
    public string? Hint { get; private set; }
    public string Explanation { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public string AnswerKeyJson { get; private set; } = "{}";
    public string AiAuthorAttribution { get; private set; } = string.Empty;
    public GeneratedExerciseReviewStatus ReviewStatus { get; private set; } = GeneratedExerciseReviewStatus.Private;

    public static GeneratedExercise Create(
        Guid jobId,
        int position,
        string exerciseType,
        string difficulty,
        string accentPolicy,
        string? direction,
        string topic,
        string prompt,
        string? hint,
        string explanation,
        string payloadJson,
        string answerKeyJson,
        string aiAuthorAttribution) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            JobId = jobId,
            Position = position,
            ExerciseType = exerciseType.Trim(),
            Difficulty = difficulty.Trim(),
            AccentPolicy = accentPolicy.Trim(),
            Direction = string.IsNullOrWhiteSpace(direction) ? null : direction.Trim(),
            Topic = topic.Trim(),
            Prompt = prompt.Trim(),
            Hint = string.IsNullOrWhiteSpace(hint) ? null : hint.Trim(),
            Explanation = explanation.Trim(),
            PayloadJson = payloadJson,
            AnswerKeyJson = answerKeyJson,
            AiAuthorAttribution = aiAuthorAttribution.Trim(),
            ReviewStatus = GeneratedExerciseReviewStatus.Private
        };

    public void SubmitForEditorialReview()
    {
        if (ReviewStatus == GeneratedExerciseReviewStatus.Private)
        {
            ReviewStatus = GeneratedExerciseReviewStatus.PendingEditorialReview;
        }
    }
}
