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

public sealed class TranslationEntry : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string RequestId { get; private set; } = string.Empty;
    public string SourceLanguage { get; private set; } = string.Empty;
    public string TargetLanguage { get; private set; } = string.Empty;
    public string InstructionLocale { get; private set; } = string.Empty;
    public string LevelCode { get; private set; } = string.Empty;
    public string SourceText { get; private set; } = string.Empty;
    public string TranslatedText { get; private set; } = string.Empty;
    public string ExplanationJson { get; private set; } = "{}";
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private TranslationEntry() { }

    public static TranslationEntry Create(
        Guid userId,
        string requestId,
        string sourceLanguage,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        string sourceText,
        string translatedText,
        string explanationJson,
        string traceId,
        DateTimeOffset createdAtUtc)
    {
        return new TranslationEntry
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RequestId = requestId.Trim(),
            SourceLanguage = sourceLanguage.Trim().ToLowerInvariant(),
            TargetLanguage = targetLanguage.Trim().ToLowerInvariant(),
            InstructionLocale = instructionLocale.Trim().ToLowerInvariant(),
            LevelCode = levelCode.Trim().ToUpperInvariant(),
            SourceText = sourceText.Trim(),
            TranslatedText = translatedText.Trim(),
            ExplanationJson = explanationJson,
            TraceId = traceId.Trim(),
            CreatedAtUtc = createdAtUtc
        };
    }
}

public sealed class AiSafetyReport : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string AgentKey { get; private set; } = string.Empty;
    public string TraceId { get; private set; } = string.Empty;
    public string Reason { get; private set; } = string.Empty;
    public string? Snippet { get; private set; }
    public AiSafetyReportStatus Status { get; private set; }
    public string? ResolutionNote { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public DateTimeOffset? ReviewedAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private AiSafetyReport() { }

    public static AiSafetyReport Create(
        Guid userId,
        string agentKey,
        string traceId,
        string reason,
        string? snippet,
        DateTimeOffset createdAtUtc)
    {
        return new AiSafetyReport
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            AgentKey = agentKey.Trim().ToLowerInvariant(),
            TraceId = traceId.Trim(),
            Reason = reason.Trim(),
            Snippet = string.IsNullOrWhiteSpace(snippet) ? null : snippet.Trim(),
            Status = AiSafetyReportStatus.Open,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void UpdateStatus(
        AiSafetyReportStatus status,
        string? resolutionNote,
        Guid? reviewedBy,
        DateTimeOffset reviewedAtUtc)
    {
        Status = status;
        ResolutionNote = string.IsNullOrWhiteSpace(resolutionNote) ? null : resolutionNote.Trim();
        ReviewedBy = reviewedBy;
        ReviewedAtUtc = reviewedAtUtc;
    }
}
