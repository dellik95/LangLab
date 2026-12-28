using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.Catalog;

public sealed record LessonProgressDto(
    Guid LessonId,
    int ProgressPercent,
    bool IsCompleted,
    string StateJson,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    Guid TrainerGeneration,
    string? LastSectionId = null,
    int ActiveDurationSec = 0);
public sealed record SaveLessonProgressRequest(
    int ProgressPercent,
    bool IsCompleted,
    string StateJson,
    string? LastSectionId = null,
    bool ResetTrainer = false,
    int ActiveDurationSec = 0,
    string? EventId = null,
    DateTimeOffset? OccurredAtUtc = null,
    Guid? ExpectedGeneration = null,
    int? ExpectedLessonVersion = null);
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
    IReadOnlyList<Guid> CompletedLessonIds,
    int LessonVersion = 0);
