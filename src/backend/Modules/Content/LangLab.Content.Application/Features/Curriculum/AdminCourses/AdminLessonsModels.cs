using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed record CreateLessonRequest(
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    int? Position = null,
    string? ContentJson = null);

public sealed record UpdateLessonRequest(
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    int Position,
    PublicationStatus Status,
    int ExpectedVersion);

public sealed record AdminLessonPreviewDto(
    Guid Id,
    Guid CourseId,
    string CourseSlug,
    string CourseTitle,
    string TargetLanguage,
    Guid ModuleId,
    string ModuleTitle,
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    PublicationStatus Status,
    int Version,
    string? ContentJson = null);
