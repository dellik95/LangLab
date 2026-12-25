using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed record CoursePackageLessonDto(
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    string? ContentJson,
    int Position,
    string Status,
    bool IsDemoPreview);

public sealed record CoursePackageModuleDto(
    string Title,
    string Summary,
    int Position,
    string Status,
    IReadOnlyList<CoursePackageLessonDto> Lessons);

public sealed record CoursePackageDto(
    string Schema,
    DateTimeOffset ExportedAtUtc,
    string Slug,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Title,
    string Summary,
    string? CoverUrl,
    string Status,
    IReadOnlyList<CoursePackageModuleDto> Modules);

public sealed record ImportCoursePackageRequest(
    string PackageJson,
    bool DryRun = true);

public sealed record ContentImportDiffItemDto(
    string EntityType,
    string Key,
    string Action,
    string Details);

public sealed record ContentImportResultDto(
    Guid JobId,
    bool DryRun,
    string Status,
    string TargetLanguage,
    string CourseSlug,
    int ModulesToCreate,
    int ModulesToUpdate,
    int LessonsToCreate,
    int LessonsToUpdate,
    IReadOnlyList<ContentImportDiffItemDto> DiffItems,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors,
    DateTimeOffset CreatedAtUtc);

public sealed record ContentImportJobDto(
    Guid Id,
    string Kind,
    string AdapterName,
    string TargetLanguage,
    string Status,
    bool DryRun,
    string SummaryReportJson,
    string? ErrorLogJson,
    Guid? ExecutedBy,
    DateTimeOffset CreatedAtUtc);
