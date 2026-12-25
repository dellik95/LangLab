
namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed record ExtractSourceResponseDto(
    string FileName,
    string SourceFormat,
    int UnitCount,
    string UnitLabel,
    string ExtractedText,
    int CharacterCount,
    bool WasTruncated,
    IReadOnlyList<string> Warnings);

public sealed record GenerateCourseBlueprintRequestDto(
    string SourceTitle,
    string SourceText,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string TargetAudience,
    string PedagogicalStyle,
    int DesiredModulesCount,
    int LessonsPerModule,
    string? AdditionalInstructions,
    bool OutlineOnly = false);

public sealed record BlueprintLessonDto(
    string Title,
    string Summary,
    string ContentJson,
    string TheoryText,
    string ExamplesText);

public sealed record BlueprintModuleDto(
    string Title,
    string Summary,
    IReadOnlyList<BlueprintLessonDto> Lessons);

public sealed record CourseBlueprintResponseDto(
    string Title,
    string Slug,
    string Summary,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string TargetAudience,
    string PedagogicalStyle,
    IReadOnlyList<BlueprintModuleDto> Modules,
    string ProviderName,
    string ModelName,
    int InputTokens,
    int OutputTokens);

public sealed record CommitCourseBlueprintRequestDto(
    string Title,
    string? Slug,
    string Summary,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string? TargetAudience,
    string? PedagogicalStyle,
    IReadOnlyList<BlueprintModuleDto> Modules);

public sealed record CommitCourseBlueprintResponseDto(
    Guid CourseId,
    string Slug,
    string Title,
    int ModulesCreated,
    int LessonsCreated);

public sealed record GenerateLessonBlocksRequestDto(
    string TopicOrTitle,
    string SourceText,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string TargetAudience,
    string PedagogicalStyle,
    string? ExistingHandbookJson,
    string? ModuleTitle = null,
    string? LessonFocus = null);

public sealed record GenerateLessonBlocksResponseDto(
    string Title,
    string Summary,
    string ContentJson,
    string TheoryText,
    string ExamplesText,
    string ProviderName,
    string ModelName);

public sealed record CustomBlockTemplateDto(
    Guid Id,
    string Name,
    string Description,
    string Category,
    string IconName,
    string? TargetLanguage,
    string BlockJson,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record SaveCustomBlockTemplateRequestDto(
    string Name,
    string? Description,
    string? Category,
    string? IconName,
    string? TargetLanguage,
    string BlockJson);
