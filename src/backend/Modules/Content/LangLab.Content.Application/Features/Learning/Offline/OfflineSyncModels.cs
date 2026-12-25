using System.Text.Json.Serialization;
using LangLab.Content.Domain.Offline;

namespace LangLab.Content.Application.Features.Learning.Offline;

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
    int RevisionNumber,
    int LessonVersion = 0);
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
    string? Program = null,
    IReadOnlyDictionary<Guid, Guid>? TrainerGenerations = null);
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
    bool ResetTrainer = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ExpectedGeneration = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? ExpectedLessonVersion = null);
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
    int CurrentRevisionNumber,
    int LessonVersion = 0);
