using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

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
