namespace LangLab.Content.Application.Features.Learning.Vocabulary.LearningPaths;

public sealed record EnrollCourseRequest(Guid CourseId);

public sealed record CourseEnrollmentDto(
    Guid EnrollmentId,
    Guid CourseId,
    string CourseSlug,
    string CourseTitle,
    string TargetLanguage,
    string LevelCode,
    DateTimeOffset StartedAtUtc,
    bool NewlyEnrolled);

public sealed record LearningPathLessonItemDto(
    Guid LessonId,
    string Slug,
    string Title,
    string Summary,
    int Position,
    bool IsCompleted,
    int ProgressPercent,
    int LexemeCount);

public sealed record LearningPathModuleDto(
    Guid ModuleId,
    string Title,
    string Summary,
    int Position,
    string Status, // Completed | Active | Locked
    int TotalLessons,
    int CompletedLessons,
    int ProgressPercent,
    Guid? NextLessonId,
    IReadOnlyList<LearningPathLessonItemDto> Lessons);

public sealed record CefrLevelNodeDto(
    string LevelCode,
    string? CourseSlug,
    Guid? CourseId,
    string? CourseTitle,
    string Status, // Completed | Active | Available | Upcoming
    int ProgressPercent);

public sealed record LearningPathDto(
    string TargetLanguage,
    Guid? ActiveCourseId,
    string? ActiveCourseSlug,
    string? ActiveCourseTitle,
    string? ActiveCourseSummary,
    string? ActiveCourseLevelCode,
    bool IsEnrolled,
    int OverallProgressPercent,
    int CompletedModulesCount,
    int InProgressModulesCount,
    int RemainingModulesCount,
    Guid? NextLessonId,
    string? NextLessonTitle,
    string? NextModuleTitle,
    IReadOnlyList<CefrLevelNodeDto> Levels,
    IReadOnlyList<LearningPathModuleDto> Modules);
