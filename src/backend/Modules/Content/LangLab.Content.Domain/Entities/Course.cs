using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class Course : AuditableAggregateRoot<Guid>, ILanguageScoped
{
    private readonly List<CourseModule> _modules = [];

    private Course() { }

    public string Slug { get; private set; } = string.Empty;
    public LanguageCode TargetLanguage { get; private set; }
    public string InstructionLocale { get; private set; } = DefaultLocales.Ukrainian;
    public string LevelScale { get; private set; } = DefaultLocales.CefrScale;
    public string LevelCode { get; private set; } = string.Empty;
    public string? Program { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Summary { get; private set; } = string.Empty;
    public string? CoverUrl { get; private set; }
    public Guid? CoverAssetId { get; private set; }
    public PublicationStatus Status { get; private set; } = PublicationStatus.Draft;
    public int Version { get; private set; } = 1;

    public IReadOnlyCollection<CourseModule> Modules => _modules.AsReadOnly();

    public static Outcome<Course> Create(
        Slug slug,
        LanguageCode targetLanguage,
        string instructionLocale,
        Level level,
        string title,
        string summary,
        string? coverUrl = null,
        string? program = null)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > ValidationLimits.TitleMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Title,
                $"Course title is required and must be at most {ValidationLimits.TitleMaxLength} characters.");
        }

        return new Course
        {
            Id = Guid.CreateVersion7(),
            Slug = slug.Value,
            TargetLanguage = targetLanguage,
            InstructionLocale = instructionLocale,
            LevelScale = level.Scale,
            LevelCode = level.Code,
            Program = NormalizeProgram(program),
            Title = title.Trim(),
            Summary = summary.Trim(),
            CoverUrl = string.IsNullOrWhiteSpace(coverUrl) ? null : coverUrl.Trim(),
            Status = PublicationStatus.Draft,
            Version = 1
        };
    }

    public CommandOutcome UpdateMetadata(
        string title,
        string summary,
        Level level,
        string instructionLocale,
        string? coverUrl,
        int expectedVersion,
        string? program = null)
    {
        if (Version != expectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.CourseVersionConflict,
                "Course has been modified by another user.");
        }

        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > ValidationLimits.TitleMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Title,
                $"Course title is required and must be at most {ValidationLimits.TitleMaxLength} characters.");
        }

        Title = title.Trim();
        Summary = summary.Trim();
        LevelScale = level.Scale;
        LevelCode = level.Code;
        Program = NormalizeProgram(program);
        InstructionLocale = instructionLocale;
        CoverUrl = string.IsNullOrWhiteSpace(coverUrl) ? null : coverUrl.Trim();
        Version++;

        return Success.Value;
    }

    private static string? NormalizeProgram(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= 80 ? trimmed : trimmed[..80].TrimEnd();
    }

    public CommandOutcome Publish(bool hasPublishedLessonInPublishedModule, int expectedVersion)
    {
        if (Version != expectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.CourseVersionConflict,
                "Course has been modified by another user.");
        }

        if (!hasPublishedLessonInPublishedModule)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.CourseCannotPublishWithoutVisibleLesson,
                "Course cannot be published without at least one published module containing a published lesson.");
        }

        Status = PublicationStatus.Published;
        Version++;
        return Success.Value;
    }

    public CommandOutcome Archive(int expectedVersion)
    {
        if (Version != expectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.CourseVersionConflict,
                "Course has been modified by another user.");
        }

        Status = PublicationStatus.Archived;
        Version++;
        return Success.Value;
    }

    public CommandOutcome MoveToDraft(int expectedVersion)
    {
        if (Version != expectedVersion)
        {
            return (DomainFailure)new ConflictFailure(
                ContentErrorCodes.CourseVersionConflict,
                "Course has been modified by another user.");
        }

        Status = PublicationStatus.Draft;
        Version++;
        return Success.Value;
    }

    public void SetCoverAsset(Guid? coverAssetId, string? coverUrl)
    {
        CoverAssetId = coverAssetId;
        CoverUrl = string.IsNullOrWhiteSpace(coverUrl) ? null : coverUrl.Trim();
        Version++;
    }
}
