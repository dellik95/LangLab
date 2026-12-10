using LangLab.Content.Domain.Offline;

namespace LangLab.Content.Application.Offline;

public sealed record OfflineLessonPackageDto(
    Guid LessonId,
    Guid ModuleId,
    string ModuleTitle,
    int ModulePosition,
    int LessonPosition,
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    string? ContentJson,
    int RevisionNumber);

public sealed record OfflineCourseManifestDto(
    Guid CourseId,
    string CourseSlug,
    string CourseTitle,
    string TargetLanguage,
    string LevelCode,
    int ManifestVersion,
    string ChecksumSha256,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<OfflineLessonPackageDto> Lessons,
    string Summary = "",
    string? CoverUrl = null,
    string InstructionLocale = "uk",
    string LevelScale = "CEFR",
    string? Program = null);

public sealed record OfflineSyncActionItem(
    string ClientEventId,
    Guid LessonId,
    string Kind, // lesson_progress | exercise_attempt
    int ProgressPercent,
    bool IsCompleted,
    int ActiveDurationSec,
    int ExpectedRevisionNumber,
    DateTimeOffset OccurredAtUtc,
    string? StateJson = null,
    string? LastSectionId = null,
    bool ResetTrainer = false);

public sealed record OfflineSyncBatchRequest(
    IReadOnlyList<OfflineSyncActionItem> Actions);

public sealed record OfflineSyncItemResultDto(
    string ClientEventId,
    Guid LessonId,
    string Status, // Applied | Duplicate | RevokedAccess | StaleRevision | Invalid
    string? Reason);

public sealed record OfflineSyncBatchResponse(
    int AppliedCount,
    int DuplicateCount,
    int RejectedCount,
    IReadOnlyList<OfflineSyncItemResultDto> Results);

public sealed record OfflineCourseSourceData(
    Guid CourseId,
    string Slug,
    string Title,
    string TargetLanguage,
    string LevelCode,
    bool IsPublished,
    IReadOnlyList<OfflineLessonPackageDto> PublishedLessons,
    string Summary = "",
    string? CoverUrl = null,
    string InstructionLocale = "uk",
    string LevelScale = "CEFR",
    string? Program = null);

public sealed record OfflineLessonCheckInfo(
    Guid LessonId,
    Guid CourseId,
    string CourseLevelCode,
    bool IsPublished,
    int CurrentRevisionNumber);

public interface IOfflineSyncRepository
{
    Task<OfflineCourseSourceData?> LoadCourseForManifestAsync(Guid courseId, CancellationToken ct);
    Task<OfflineSyncEvent?> FindSyncEventAsync(Guid userId, string clientEventId, CancellationToken ct);
    Task<OfflineLessonCheckInfo?> GetLessonCheckInfoAsync(Guid lessonId, CancellationToken ct);
    Task ApplyLessonProgressAsync(Guid userId, Guid lessonId, int progressPercent, bool isCompleted, int activeDurationSec, DateTimeOffset nowUtc, string? stateJson, string? lastSectionId, bool resetTrainer, CancellationToken ct);
    Task AddSyncEventAsync(OfflineSyncEvent syncEvent, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
