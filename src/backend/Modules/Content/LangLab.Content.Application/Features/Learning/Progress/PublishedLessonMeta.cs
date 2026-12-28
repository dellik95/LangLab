namespace LangLab.Content.Application.Features.Learning.Progress;

public sealed record PublishedLessonMeta(
    Guid LessonId,
    string LessonTitle,
    Guid ModuleId,
    string ModuleTitle,
    int ModulePosition,
    int LessonPosition,
    Guid CourseId,
    string CourseSlug,
    string CourseTitle,
    string CourseLevelCode,
    string? CourseCoverUrl,
    string TargetLanguage,
    string? ContentJson,
    int LessonVersion = 0);
