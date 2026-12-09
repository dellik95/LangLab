namespace LangLab.Ai.Contracts;

public sealed record AiCourseBlueprintRequest(
    Guid RequestedByUserId,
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
    string TraceId,
    bool OutlineOnly = false);

public sealed record AiBlueprintLessonDraft(
    string Title,
    string Summary,
    string ContentJson,
    string TheoryText,
    string ExamplesText);

public sealed record AiBlueprintModuleDraft(
    string Title,
    string Summary,
    IReadOnlyList<AiBlueprintLessonDraft> Lessons);

public sealed record AiCourseBlueprintResult(
    string Title,
    string Slug,
    string Summary,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string TargetAudience,
    string PedagogicalStyle,
    IReadOnlyList<AiBlueprintModuleDraft> Modules,
    string ProviderName,
    string ModelName,
    int InputTokens,
    int OutputTokens);

public sealed record AiLessonHandbookRequest(
    Guid RequestedByUserId,
    string TopicOrTitle,
    string SourceText,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string TargetAudience,
    string PedagogicalStyle,
    string? ExistingHandbookJson,
    string TraceId,
    string? ModuleTitle = null,
    string? LessonFocus = null);

public sealed record AiLessonHandbookResult(
    string Title,
    string Summary,
    string ContentJson,
    string TheoryText,
    string ExamplesText,
    string ProviderName,
    string ModelName,
    int InputTokens,
    int OutputTokens);

/// <summary>
/// Cross-module contract allowing Content CMS Studio to generate structured courses
/// and interactive lesson handbooks from uploaded presentations/documents/notes
/// while keeping strict module boundaries between Content and AI.
/// </summary>
public interface IAiCourseArchitect
{
    Task<AiCourseBlueprintResult> GenerateCourseBlueprintAsync(
        AiCourseBlueprintRequest request,
        CancellationToken cancellationToken = default);

    Task<AiLessonHandbookResult> GenerateLessonHandbookAsync(
        AiLessonHandbookRequest request,
        CancellationToken cancellationToken = default);
}
