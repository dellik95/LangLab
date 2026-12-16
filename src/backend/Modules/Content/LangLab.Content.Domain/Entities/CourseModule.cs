using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class CourseModule : AuditableEntity<Guid>
{
    private readonly List<Lesson> _lessons = [];

    private CourseModule() { }

    public Guid CourseId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Summary { get; private set; } = string.Empty;
    public int Position { get; private set; } = ContentLimits.InitialPosition;
    public PublicationStatus Status { get; private set; } = PublicationStatus.Draft;
    public int Version { get; private set; } = 1;

    public IReadOnlyCollection<Lesson> Lessons => _lessons.AsReadOnly();

    public static Outcome<CourseModule> Create(Guid courseId, string title, string summary, int position)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > ValidationLimits.TitleMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Title,
                $"Module title is required and must be at most {ValidationLimits.TitleMaxLength} characters.");
        }

        return new CourseModule
        {
            Id = Guid.CreateVersion7(),
            CourseId = courseId,
            Title = title.Trim(),
            Summary = summary.Trim(),
            Position = Math.Max(ContentLimits.InitialPosition, position),
            Status = PublicationStatus.Draft,
            Version = 1
        };
    }

    public CommandOutcome Update(string title, string summary, PublicationStatus status, int expectedVersion)
    {
        if (Version != expectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.ModuleVersionConflict,
                "Module has been modified by another user.");
        }

        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > ValidationLimits.TitleMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Title,
                $"Module title is required and must be at most {ValidationLimits.TitleMaxLength} characters.");
        }

        Title = title.Trim();
        Summary = summary.Trim();
        Status = status;
        Version++;
        return Success.Value;
    }

    public void Archive()
    {
        if (Status == PublicationStatus.Archived) return;
        Status = PublicationStatus.Archived;
        Version++;
    }

    // Change the parent rowversion even for two simultaneous appends to an empty module.
    public void RecordLessonOrderChange() => Version++;

    public void SetPosition(int newPosition)
    {
        Position = newPosition;
        Version++;
    }
}
