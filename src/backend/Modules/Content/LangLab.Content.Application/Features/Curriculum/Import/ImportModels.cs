using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.Import;

public sealed record LocalizedMetadataInput(
    string? Title = null,
    string? Summary = null,
    string? Program = null);
public sealed record ImportedLessonInput(
    string SourceKey,
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    int Position,
    string? ContentJson = null,
    bool IsDemoPreview = false,
    IReadOnlyDictionary<string, LocalizedMetadataInput>? Localizations = null)
{
    public IReadOnlyCollection<Guid> ImageIds { get; init; } = [];
}

public sealed record ImportedModuleInput(
    string SourceKey,
    string Title,
    string Summary,
    int Position,
    IReadOnlyList<ImportedLessonInput> Lessons,
    IReadOnlyDictionary<string, LocalizedMetadataInput>? Localizations = null);
public sealed record ImportedCourseInput(
    string SourceKey,
    string Slug,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Title,
    string Summary,
    IReadOnlyList<ImportedModuleInput> Modules,
    string? CoverUrl = null,
    string? Program = null,
    IReadOnlyDictionary<string, LocalizedMetadataInput>? Localizations = null)
{
    public Guid? CoverAssetId { get; init; }
    public IReadOnlyList<string> ArchiveSourceKeys { get; init; } = [];
    public IReadOnlyList<string> LibraryImageUrls { get; init; } = [];
}
public sealed record ImportSummaryReport(
    string Source,
    string TargetLanguage,
    bool DryRun,
    int CreatedCourses,
    int CreatedModules,
    int CreatedLessons,
    int UpdatedLessons,
    int SkippedLessons,
    int ConflictCount,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors)
{
    public LessonEnrichmentReport? Enrichment { get; init; }
    public int CreatedImages { get; init; }
    public IReadOnlyList<ImportDecision> Decisions { get; init; } = [];
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<ImportAction>))]
public enum ImportAction
{
    CreateCourse,
    CreateModule,
    Conflict,
    MoveModule,
    CreateLesson,
    SkipLesson,
    UpdateLesson,
    ArchiveLesson,
    ArchiveModule,
    RefreshLessonMetadata
}

public sealed record ImportDecision(string SourceKey, ImportAction Action);

public sealed record ImportLesson(Guid Id, string Title, string SourceKey, string ContentJson,
    string LevelScale, string LevelCode, string InstructionLocale, bool Published)
{
    public const string HandbookSchema = "langlab.handbook.v1";
}

public sealed record ImportImage(Guid Id, string Sha256, string PublicUrl);
