using LangLab.Content.Domain.Entities;

namespace LangLab.ContentImporter;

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
    IReadOnlyDictionary<string, LocalizedMetadataInput>? Localizations = null);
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
    IReadOnlyDictionary<string, LocalizedMetadataInput>? Localizations = null);
public sealed record ImportSummaryReport(
    string Adapter,
    string TargetLanguage,
    bool DryRun,
    int CreatedCourses,
    int CreatedModules,
    int CreatedLessons,
    int UpdatedLessons,
    int SkippedLessons,
    int ConflictCount,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors);
