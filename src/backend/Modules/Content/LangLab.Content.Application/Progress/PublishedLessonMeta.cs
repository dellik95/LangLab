using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Progress;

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
