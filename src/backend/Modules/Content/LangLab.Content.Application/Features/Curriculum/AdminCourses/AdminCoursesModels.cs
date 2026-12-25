using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public static class ContentPaginationDefaults
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
}
public sealed record AdminCoursesQuery(
    string? Search = null,
    string? TargetLanguage = null,
    string? LevelCode = null,
    PublicationStatus? Status = null,
    int Page = ContentPaginationDefaults.DefaultPage,
    int PageSize = ContentPaginationDefaults.DefaultPageSize,
    string? Program = null);
public sealed record AdminCourseSummaryDto(
    Guid Id,
    string Slug,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Title,
    string Summary,
    string? CoverUrl,
    PublicationStatus Status,
    int Version,
    int ModuleCount,
    int LessonCount,
    DateTimeOffset CreatedAtUtc,
    string? Program = null);
public sealed record AdminLessonDetailDto(
    Guid Id,
    Guid ModuleId,
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    int Position,
    PublicationStatus Status,
    int Version,
    string? ContentJson = null,
    LessonReviewStatus ReviewStatus = LessonReviewStatus.Draft,
    string? ReviewComment = null,
    bool IsDemoPreview = false);
public sealed record AdminModuleDetailDto(
    Guid Id,
    Guid CourseId,
    string Title,
    string Summary,
    int Position,
    PublicationStatus Status,
    int Version,
    IReadOnlyList<AdminLessonDetailDto> Lessons);
public sealed record AdminCourseDetailDto(
    Guid Id,
    string Slug,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Title,
    string Summary,
    string? CoverUrl,
    PublicationStatus Status,
    int Version,
    IReadOnlyList<AdminModuleDetailDto> Modules,
    string? Program = null);
public sealed record PagedCoursesResponse(
    IReadOnlyList<AdminCourseSummaryDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
public sealed record CreateCourseRequest(
    string Slug,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Title,
    string Summary,
    string? CoverUrl = null,
    string? Program = null);
public sealed record UpdateCourseRequest(
    string Title,
    string Summary,
    string LevelScale,
    string LevelCode,
    string InstructionLocale,
    string? CoverUrl,
    int ExpectedVersion,
    string? Program = null);
public sealed record ChangeCourseStatusRequest(PublicationStatus TargetStatus, int ExpectedVersion);
