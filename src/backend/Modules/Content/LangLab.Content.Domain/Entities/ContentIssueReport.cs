using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class ContentIssueReport : Entity<Guid>
{
    public Guid LessonId { get; private set; }
    public string TargetLanguage { get; private set; } = "es";
    public Guid ReportedBy { get; private set; }
    public string Category { get; private set; } = "Typo";
    public string Description { get; private set; } = string.Empty;
    public string AttachmentsJson { get; private set; } = "[]";
    public ContentIssueStatus Status { get; private set; } = ContentIssueStatus.Open;
    public Guid? ResolvedBy { get; private set; }
    public string? ResolutionNote { get; private set; }
    public DateTimeOffset? ResolvedAtUtc { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private ContentIssueReport() { }

    public static ContentIssueReport Create(
        Guid lessonId,
        string targetLanguage,
        Guid reportedBy,
        string category,
        string description,
        DateTimeOffset createdAtUtc,
        string? attachmentsJson = null)
    {
        return new ContentIssueReport
        {
            Id = Guid.CreateVersion7(),
            LessonId = lessonId,
            TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant(),
            ReportedBy = reportedBy,
            Category = string.IsNullOrWhiteSpace(category) ? "Typo" : category.Trim(),
            Description = description.Trim(),
            AttachmentsJson = string.IsNullOrWhiteSpace(attachmentsJson) ? "[]" : attachmentsJson.Trim(),
            Status = ContentIssueStatus.Open,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void UpdateStatus(
        ContentIssueStatus status,
        Guid? resolvedBy,
        string? resolutionNote,
        DateTimeOffset nowUtc)
    {
        Status = status;
        ResolutionNote = string.IsNullOrWhiteSpace(resolutionNote) ? null : resolutionNote.Trim();
        if (status is ContentIssueStatus.Resolved or ContentIssueStatus.Dismissed)
        {
            ResolvedBy = resolvedBy;
            ResolvedAtUtc = nowUtc;
        }
    }
}
