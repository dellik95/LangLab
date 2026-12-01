using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class Language
{
    private Language() { }

    public LanguageCode Code { get; private set; }
    public string DefaultVariant { get; private set; } = string.Empty;
    public string NativeName { get; private set; } = string.Empty;
    public string DisplayNamesJson { get; private set; } = "{}";
    public bool IsEnabled { get; private set; }
    public string LevelScale { get; private set; } = DefaultLocales.CefrScale;
    public WritingDirection WritingDirection { get; private set; } = WritingDirection.Ltr;
    public string AccentColor { get; private set; } = SpanishLanguageSeed.AccentColor;
    public string SpecialCharsJson { get; private set; } = "[]";
    public string TtsVoice { get; private set; } = string.Empty;
    public string SttLocale { get; private set; } = string.Empty;
    public string NormalizationProfile { get; private set; } = string.Empty;

    public static Language Create(
        LanguageCode code,
        string defaultVariant,
        string nativeName,
        string displayNamesJson,
        bool isEnabled,
        string levelScale,
        WritingDirection writingDirection,
        string accentColor,
        string specialCharsJson,
        string ttsVoice,
        string sttLocale,
        string normalizationProfile) => new()
    {
        Code = code,
        DefaultVariant = defaultVariant,
        NativeName = nativeName,
        DisplayNamesJson = displayNamesJson,
        IsEnabled = isEnabled,
        LevelScale = levelScale,
        WritingDirection = writingDirection,
        AccentColor = accentColor,
        SpecialCharsJson = specialCharsJson,
        TtsVoice = ttsVoice,
        SttLocale = sttLocale,
        NormalizationProfile = normalizationProfile
    };
}

public sealed class Course : AuditableAggregateRoot<Guid>, ILanguageScoped
{
    private readonly List<CourseModule> _modules = [];

    private Course() { }

    public string Slug { get; private set; } = string.Empty;
    public LanguageCode TargetLanguage { get; private set; }
    public string InstructionLocale { get; private set; } = DefaultLocales.Ukrainian;
    public string LevelScale { get; private set; } = DefaultLocales.CefrScale;
    public string LevelCode { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string Summary { get; private set; } = string.Empty;
    public string? CoverUrl { get; private set; }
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
        string? coverUrl = null)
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
        int expectedVersion)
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
        InstructionLocale = instructionLocale;
        CoverUrl = string.IsNullOrWhiteSpace(coverUrl) ? null : coverUrl.Trim();
        Version++;

        return Success.Value;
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
}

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

    public void SetPosition(int newPosition)
    {
        Position = newPosition;
        Version++;
    }
}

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

public sealed class LessonProgress : Entity<Guid>
{
    private LessonProgress() { }

    public Guid UserId { get; private set; }
    public Guid LessonId { get; private set; }
    public int ProgressPercent { get; private set; }
    public bool IsCompleted { get; private set; }
    public string StateJson { get; private set; } = "{}";
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public static LessonProgress Create(
        Guid userId,
        Guid lessonId,
        int progressPercent,
        bool isCompleted,
        string stateJson,
        DateTimeOffset nowUtc)
    {
        var clampedPercent = Math.Clamp(progressPercent, ContentLimits.MinProgressPercent, ContentLimits.MaxProgressPercent);
        var completed = isCompleted || clampedPercent >= ContentLimits.MaxProgressPercent;
        return new LessonProgress
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            LessonId = lessonId,
            ProgressPercent = completed ? ContentLimits.MaxProgressPercent : clampedPercent,
            IsCompleted = completed,
            StateJson = string.IsNullOrWhiteSpace(stateJson) ? "{}" : stateJson,
            UpdatedAtUtc = nowUtc,
            CompletedAtUtc = completed ? nowUtc : null
        };
    }

    public void Update(int progressPercent, bool isCompleted, string stateJson, DateTimeOffset nowUtc)
    {
        var clampedPercent = Math.Clamp(progressPercent, ContentLimits.MinProgressPercent, ContentLimits.MaxProgressPercent);
        var completed = IsCompleted || isCompleted || clampedPercent >= ContentLimits.MaxProgressPercent;
        ProgressPercent = completed ? ContentLimits.MaxProgressPercent : clampedPercent;
        IsCompleted = completed;
        StateJson = string.IsNullOrWhiteSpace(stateJson) ? "{}" : stateJson;
        UpdatedAtUtc = nowUtc;
        if (completed && CompletedAtUtc is null)
        {
            CompletedAtUtc = nowUtc;
        }
    }
}

public sealed class ImportMap : Entity<Guid>
{
    private ImportMap() { }

    public string SourceKey { get; private set; } = string.Empty;
    public string SourceHash { get; private set; } = string.Empty;
    public Guid TargetId { get; private set; }
    public ImportEntityType TargetEntityType { get; private set; }
    public DateTimeOffset ImportedAtUtc { get; private set; }
    public bool HasManualEdits { get; private set; }

    public static ImportMap Create(
        string sourceKey,
        string sourceHash,
        Guid targetId,
        ImportEntityType entityType,
        DateTimeOffset importedAtUtc) => new()
    {
        Id = Guid.CreateVersion7(),
        SourceKey = sourceKey,
        SourceHash = sourceHash,
        TargetId = targetId,
        TargetEntityType = entityType,
        ImportedAtUtc = importedAtUtc,
        HasManualEdits = false
    };

    public void RecordReimport(string sourceHash, DateTimeOffset importedAtUtc)
    {
        SourceHash = sourceHash;
        ImportedAtUtc = importedAtUtc;
    }

    public void MarkManuallyEdited() => HasManualEdits = true;
}
