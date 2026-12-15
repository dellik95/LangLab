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

    public const string AgentRequestPrefix = "exgen:";
    public string AgentRequestId() => $"{AgentRequestPrefix}{Id:N}";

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

    public void MarkCompleted(string? promptVersion, string? model, string traceId, DateTimeOffset nowUtc)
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
        StartRequestKey = string.IsNullOrWhiteSpace(startRequestKey) ? null : startRequestKey.Trim();
    }
}
