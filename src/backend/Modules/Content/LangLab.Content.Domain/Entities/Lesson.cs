using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class Lesson : AuditableEntity<Guid>
{
    private Lesson() { }

    public Guid ModuleId { get; private set; }
    public string Slug { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Summary { get; private set; } = string.Empty;
    public string TheoryText { get; private set; } = string.Empty;
    public string ExamplesText { get; private set; } = string.Empty;
    public string? ContentJson { get; private set; }
    public int Position { get; private set; } = ContentLimits.InitialPosition;
    public PublicationStatus Status { get; private set; } = PublicationStatus.Draft;
    public LessonReviewStatus ReviewStatus { get; private set; } = LessonReviewStatus.Draft;
    public string? ReviewComment { get; private set; }
    public DateTimeOffset? SubmittedForReviewAtUtc { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public DateTimeOffset? ReviewedAtUtc { get; private set; }
    public Guid? PublishedRevisionId { get; private set; }
    public bool IsDemoPreview { get; private set; }
    public string? SourceKey { get; private set; }
    public bool SourceManaged { get; private set; }
    public int Version { get; private set; } = 1;

    public static Outcome<Lesson> Create(
        Guid moduleId,
        Slug slug,
        string title,
        string summary,
        string theoryText,
        string examplesText,
        int position,
        string? sourceKey = null,
        bool sourceManaged = false,
        string? contentJson = null)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > ValidationLimits.TitleMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Title,
                $"Lesson title is required and must be at most {ValidationLimits.TitleMaxLength} characters.");
        }

        return new Lesson
        {
            Id = Guid.CreateVersion7(),
            ModuleId = moduleId,
            Slug = slug.Value,
            Title = title.Trim(),
            Summary = summary.Trim(),
            TheoryText = theoryText,
            ExamplesText = examplesText,
            ContentJson = string.IsNullOrWhiteSpace(contentJson) ? null : contentJson,
            Position = Math.Max(ContentLimits.InitialPosition, position),
            Status = PublicationStatus.Draft,
            SourceKey = sourceKey,
            SourceManaged = sourceManaged,
            Version = 1
        };
    }

    public CommandOutcome Update(
        string title,
        string summary,
        string theoryText,
        string examplesText,
        int position,
        PublicationStatus status,
        int expectedVersion,
        bool markManuallyEdited = true)
    {
        if (Version != expectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.LessonVersionConflict,
                "Lesson has been modified by another user.");
        }

        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > ValidationLimits.TitleMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Title,
                $"Lesson title is required and must be at most {ValidationLimits.TitleMaxLength} characters.");
        }

        Title = title.Trim();
        Summary = summary.Trim();
        TheoryText = theoryText;
        ExamplesText = examplesText;
        Position = Math.Max(ContentLimits.InitialPosition, position);
        Status = status;
        if (markManuallyEdited)
        {
            SourceManaged = false;
        }

        Version++;
        return Success.Value;
    }

    public void UpdateContentBlocks(
        string? contentJson,
        string? title = null,
        string? summary = null,
        string? theoryText = null,
        string? examplesText = null,
        bool? isDemoPreview = null,
        PublicationStatus? status = null)
    {
        if (status.HasValue) Status = status.Value;
        ContentJson = string.IsNullOrWhiteSpace(contentJson) ? null : contentJson;
        if (!string.IsNullOrWhiteSpace(title)) Title = title.Trim();
        if (summary is not null) Summary = summary.Trim();
        if (theoryText is not null) TheoryText = theoryText;
        if (examplesText is not null) ExamplesText = examplesText;
        if (isDemoPreview.HasValue) IsDemoPreview = isDemoPreview.Value;
        SourceManaged = false;
        if (ReviewStatus == LessonReviewStatus.Rejected)
        {
            ReviewStatus = LessonReviewStatus.Draft;
        }
        Version++;
    }

    public void SetPosition(int newPosition)
    {
        Position = Math.Max(ContentLimits.InitialPosition, newPosition);
        Version++;
    }

    public void MoveByEditor(Guid moduleId, int position)
    {
        MoveToModule(moduleId, position);
        SourceManaged = false;
    }

    public void MoveToModule(Guid newModuleId, int newPosition)
    {
        ModuleId = newModuleId;
        Position = Math.Max(ContentLimits.InitialPosition, newPosition);
        Version++;
    }

    public void SubmitForReview(DateTimeOffset submittedAtUtc)
    {
        ReviewStatus = LessonReviewStatus.InReview;
        SubmittedForReviewAtUtc = submittedAtUtc;
        ReviewComment = null;
        Version++;
    }

    public void ApproveReview(Guid reviewerId, string? comment, DateTimeOffset reviewedAtUtc)
    {
        ReviewStatus = LessonReviewStatus.Approved;
        ReviewedBy = reviewerId;
        ReviewedAtUtc = reviewedAtUtc;
        ReviewComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        Version++;
    }

    public void RejectReview(Guid reviewerId, string comment, DateTimeOffset reviewedAtUtc)
    {
        ReviewStatus = LessonReviewStatus.Rejected;
        ReviewedBy = reviewerId;
        ReviewedAtUtc = reviewedAtUtc;
        ReviewComment = comment.Trim();
        Version++;
    }

    public void PublishWithRevision(Guid revisionId)
    {
        Status = PublicationStatus.Published;
        ReviewStatus = LessonReviewStatus.Approved;
        PublishedRevisionId = revisionId;
        Version++;
    }

    public void Archive()
    {
        if (Status == PublicationStatus.Archived) return;
        Status = PublicationStatus.Archived;
        IsDemoPreview = false;
        Version++;
    }

    public void SetDemoPreview(bool isDemoPreview)
    {
        IsDemoPreview = isDemoPreview;
        Version++;
    }

    public void UpdateFromImport(
        string title,
        string summary,
        string theoryText,
        string examplesText,
        int position,
        string? contentJson = null)
    {
        Title = title.Trim();
        Summary = summary.Trim();
        TheoryText = theoryText;
        ExamplesText = examplesText;
        ContentJson = string.IsNullOrWhiteSpace(contentJson) ? null : contentJson;
        Position = Math.Max(ContentLimits.InitialPosition, position);
        Version++;
    }
}
