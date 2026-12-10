using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Catalog;

public sealed record LessonProgressDto(
    Guid LessonId,
    int ProgressPercent,
    bool IsCompleted,
    string StateJson,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? LastSectionId = null,
    int ActiveDurationSec = 0);

public sealed record SaveLessonProgressRequest(
    int ProgressPercent,
    bool IsCompleted,
    string StateJson,
    string? LastSectionId = null,
    bool ResetTrainer = false);

public sealed record CourseProgressSummaryDto(
    Guid CourseId,
    string CourseSlug,
    int TotalLessons,
    int CompletedLessons,
    int ProgressPercent,
    IReadOnlyList<Guid> CompletedLessonIds);

public sealed record PublishedLessonDto(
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
    string? ContentJson,
    Guid? PreviousLessonId,
    Guid? NextLessonId,
    IReadOnlyList<PublicSyllabusModuleDto> Syllabus,
    LessonProgressDto? Progress,
    IReadOnlyList<Guid> CompletedLessonIds);

public interface ILessonPlayerRepository
{
    Task<Course?> FindPublishedCourseContainingLessonAsync(Guid lessonId, CancellationToken cancellationToken = default);
    Task<Course?> FindPublishedCourseBySlugAsync(string slug, CancellationToken cancellationToken = default);
    Task<LessonProgress?> FindLessonProgressAsync(Guid userId, Guid lessonId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Guid>> FindCompletedLessonIdsForCourseAsync(Guid userId, Guid courseId, CancellationToken cancellationToken = default);
    Task<LessonProgress> UpsertLessonProgressAsync(
        Guid userId,
        Guid lessonId,
        int progressPercent,
        bool isCompleted,
        string stateJson,
        DateTimeOffset nowUtc,
        string? lastSectionId = null,
        bool resetTrainer = false,
        CancellationToken cancellationToken = default);
}
