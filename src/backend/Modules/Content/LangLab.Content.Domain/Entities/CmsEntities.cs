using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class LessonRevision : Entity<Guid>
{
    public Guid LessonId { get; private set; }
    public string TargetLanguage { get; private set; } = "es";
    public int RevisionNumber { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Summary { get; private set; } = string.Empty;
    public string TheoryText { get; private set; } = string.Empty;
    public string ExamplesText { get; private set; } = string.Empty;
    public string? ContentJson { get; private set; }
    public string? ChangeSummary { get; private set; }
    public bool IsPublishedSnapshot { get; private set; }
    public Guid? CreatedBy { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private LessonRevision() { }

    public static LessonRevision Create(
        Guid lessonId,
        string targetLanguage,
        int revisionNumber,
        string title,
        string summary,
        string theoryText,
        string examplesText,
        string? contentJson,
        string? changeSummary,
        bool isPublishedSnapshot,
        Guid? createdBy,
        DateTimeOffset createdAtUtc)
    {
        return new LessonRevision
        {
            Id = Guid.CreateVersion7(),
            LessonId = lessonId,
            TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant(),
            RevisionNumber = Math.Max(1, revisionNumber),
            Title = title.Trim(),
            Summary = summary.Trim(),
            TheoryText = theoryText,
            ExamplesText = examplesText,
            ContentJson = string.IsNullOrWhiteSpace(contentJson) ? null : contentJson,
            ChangeSummary = string.IsNullOrWhiteSpace(changeSummary) ? null : changeSummary.Trim(),
            IsPublishedSnapshot = isPublishedSnapshot,
            CreatedBy = createdBy,
            CreatedAtUtc = createdAtUtc
        };
    }
}

public sealed class MediaAsset : Entity<Guid>
{
    public string StorageKey { get; private set; } = string.Empty;
    public string PublicUrl { get; private set; } = string.Empty;
    public string FileName { get; private set; } = string.Empty;
    public string MimeType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public string Sha256 { get; private set; } = string.Empty;
    public MediaAssetKind Kind { get; private set; }
    public string? AltText { get; private set; }
    public string? Language { get; private set; }
    public string? TranscriptText { get; private set; }
    public string? SubtitlesVtt { get; private set; }
    public MediaScanStatus ScanStatus { get; private set; } = MediaScanStatus.Clean;
    public Guid? UploadedBy { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private MediaAsset() { }

    public static MediaAsset Create(
        Guid id,
        string storageKey,
        string publicUrl,
        string fileName,
        string mimeType,
        long sizeBytes,
        string sha256,
        MediaAssetKind kind,
        string? altText,
        string? language,
        string? transcriptText,
        string? subtitlesVtt,
        MediaScanStatus scanStatus,
        Guid? uploadedBy,
        DateTimeOffset createdAtUtc)
    {
        return new MediaAsset
        {
            Id = id == Guid.Empty ? Guid.CreateVersion7() : id,
            StorageKey = storageKey.Trim(),
            PublicUrl = publicUrl.Trim(),
            FileName = fileName.Trim(),
            MimeType = mimeType.Trim().ToLowerInvariant(),
            SizeBytes = Math.Max(0, sizeBytes),
            Sha256 = sha256.Trim().ToLowerInvariant(),
            Kind = kind,
            AltText = string.IsNullOrWhiteSpace(altText) ? null : altText.Trim(),
            Language = string.IsNullOrWhiteSpace(language) ? null : language.Trim().ToLowerInvariant(),
            TranscriptText = string.IsNullOrWhiteSpace(transcriptText) ? null : transcriptText.Trim(),
            SubtitlesVtt = string.IsNullOrWhiteSpace(subtitlesVtt) ? null : subtitlesVtt.Trim(),
            ScanStatus = scanStatus,
            UploadedBy = uploadedBy,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void UpdateMetadata(
        string? altText,
        string? language,
        string? transcriptText,
        string? subtitlesVtt)
    {
        AltText = string.IsNullOrWhiteSpace(altText) ? null : altText.Trim();
        Language = string.IsNullOrWhiteSpace(language) ? null : language.Trim().ToLowerInvariant();
        TranscriptText = string.IsNullOrWhiteSpace(transcriptText) ? null : transcriptText.Trim();
        SubtitlesVtt = string.IsNullOrWhiteSpace(subtitlesVtt) ? null : subtitlesVtt.Trim();
    }
}

public sealed class ContentImportJob : Entity<Guid>
{
    public string Kind { get; private set; } = "CoursePackage";
    public string AdapterName { get; private set; } = "canonical-json-v1";
    public string TargetLanguage { get; private set; } = "es";
    public ContentImportJobStatus Status { get; private set; } = ContentImportJobStatus.Preview;
    public bool DryRun { get; private set; }
    public string SummaryReportJson { get; private set; } = "{}";
    public string? ErrorLogJson { get; private set; }
    public Guid? ExecutedBy { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private ContentImportJob() { }

    public static ContentImportJob Create(
        string kind,
        string adapterName,
        string targetLanguage,
        ContentImportJobStatus status,
        bool dryRun,
        string summaryReportJson,
        string? errorLogJson,
        Guid? executedBy,
        DateTimeOffset createdAtUtc)
    {
        return new ContentImportJob
        {
            Id = Guid.CreateVersion7(),
            Kind = kind.Trim(),
            AdapterName = adapterName.Trim(),
            TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant(),
            Status = status,
            DryRun = dryRun,
            SummaryReportJson = string.IsNullOrWhiteSpace(summaryReportJson) ? "{}" : summaryReportJson,
            ErrorLogJson = string.IsNullOrWhiteSpace(errorLogJson) ? null : errorLogJson,
            ExecutedBy = executedBy,
            CreatedAtUtc = createdAtUtc
        };
    }
}

public sealed class ContentIssueReport : Entity<Guid>
{
    public Guid LessonId { get; private set; }
    public string TargetLanguage { get; private set; } = "es";
    public Guid ReportedBy { get; private set; }
    public string Category { get; private set; } = "Typo";
    public string Description { get; private set; } = string.Empty;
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
        DateTimeOffset createdAtUtc)
    {
        return new ContentIssueReport
        {
            Id = Guid.CreateVersion7(),
            LessonId = lessonId,
            TargetLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "es" : targetLanguage.Trim().ToLowerInvariant(),
            ReportedBy = reportedBy,
            Category = string.IsNullOrWhiteSpace(category) ? "Typo" : category.Trim(),
            Description = description.Trim(),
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
