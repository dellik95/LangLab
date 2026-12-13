using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

public sealed class AiExecutionLog : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string RequestId { get; private set; } = string.Empty;
    public string AgentKey { get; private set; } = string.Empty;
    public Guid? AgentVersionId { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string Model { get; private set; } = string.Empty;
    public string PromptVersion { get; private set; } = string.Empty;
    public string TargetLanguage { get; private set; } = string.Empty;
    public string InstructionLocale { get; private set; } = string.Empty;
    public string LevelCode { get; private set; } = string.Empty;
    public int InputTokens { get; private set; }
    public int OutputTokens { get; private set; }
    public decimal CostUsd { get; private set; }
    public string Currency { get; private set; } = "USD";
    public int DurationMs { get; private set; }
    public AiExecutionStatus Status { get; private set; }
    public string? ErrorCode { get; private set; }
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private AiExecutionLog() { }

    public static AiExecutionLog Create(
        Guid userId,
        string requestId,
        string agentKey,
        Guid? agentVersionId,
        string provider,
        string model,
        string promptVersion,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        int inputTokens,
        int outputTokens,
        decimal costUsd,
        int durationMs,
        AiExecutionStatus status,
        string? errorCode,
        string traceId,
        DateTimeOffset createdAtUtc)
    {
        return new AiExecutionLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RequestId = requestId.Trim(),
            AgentKey = agentKey.Trim().ToLowerInvariant(),
            AgentVersionId = agentVersionId,
            Provider = provider.Trim(),
            Model = model.Trim(),
            PromptVersion = promptVersion.Trim(),
            TargetLanguage = targetLanguage.Trim().ToLowerInvariant(),
            InstructionLocale = instructionLocale.Trim().ToLowerInvariant(),
            LevelCode = levelCode.Trim().ToUpperInvariant(),
            InputTokens = Math.Max(0, inputTokens),
            OutputTokens = Math.Max(0, outputTokens),
            CostUsd = Math.Max(0m, costUsd),
            Currency = "USD",
            DurationMs = Math.Max(0, durationMs),
            Status = status,
            ErrorCode = errorCode,
            TraceId = traceId.Trim(),
            CreatedAtUtc = createdAtUtc
        };
    }
}
