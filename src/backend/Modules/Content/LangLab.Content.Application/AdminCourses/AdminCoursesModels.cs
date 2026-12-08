using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.AdminCourses;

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

public interface IAdminContentRepository
{
    Task<PagedCoursesResponse> SearchCoursesAsync(AdminCoursesQuery query, CancellationToken cancellationToken = default);
    Task<Course?> FindCourseWithTreeAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<Course?> FindCourseByIdAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task<bool> CourseSlugExistsAsync(string slug, CancellationToken cancellationToken = default);
    Task<bool> HasPublishedVisibleLessonAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task AddCourseAsync(Course course, CancellationToken cancellationToken = default);
    Task<CourseModule?> FindModuleWithLessonsAsync(Guid moduleId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CourseModule>> GetCourseModulesOrderedAsync(Guid courseId, CancellationToken cancellationToken = default);
    Task AddModuleAsync(CourseModule module, CancellationToken cancellationToken = default);
    Task RemoveModuleAsync(CourseModule module, CancellationToken cancellationToken = default);
    Task ReorderModulesAsync(IReadOnlyList<CourseModule> orderedModules, CancellationToken cancellationToken = default);
    Task<Lesson?> FindLessonByIdAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<bool> LessonSlugExistsInModuleAsync(Guid moduleId, string slug, Guid? excludeLessonId, CancellationToken cancellationToken = default);
    Task<int> GetNextLessonPositionAsync(Guid moduleId, CancellationToken cancellationToken = default);
    Task AddLessonAsync(Lesson lesson, CancellationToken cancellationToken = default);
    Task RemoveLessonAsync(Lesson lesson, CancellationToken cancellationToken = default);
    Task<AdminLessonPreviewDto?> FindLessonPreviewAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task MarkImportManuallyEditedAsync(Guid targetId, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
    Task InvalidateCatalogCacheAsync(CancellationToken cancellationToken = default);
}
