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
