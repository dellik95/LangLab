using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed record ReorderLessonsRequest(IReadOnlyList<Guid> OrderedLessonIds, IReadOnlyDictionary<Guid, int>? ExpectedVersions = null);

public sealed record MoveLessonRequest(Guid TargetModuleId, int? Position = null, int? ExpectedVersion = null);

public sealed record SaveLessonBlocksRequest(
    string? Title,
    string? Summary,
    string? TheoryText,
    string? ExamplesText,
    string? ContentJson,
    string? ChangeSummary,
    bool? IsDemoPreview = null,
    PublicationStatus? Status = null,
    int? ExpectedVersion = null);

public sealed record ReviewDecisionRequest(string? Comment, int? ExpectedVersion = null);

public sealed record LessonRevisionDto(
    Guid Id,
    Guid LessonId,
    string TargetLanguage,
    int RevisionNumber,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    string? ContentJson,
    string? ChangeSummary,
    bool IsPublishedSnapshot,
    Guid? CreatedBy,
    DateTimeOffset CreatedAtUtc);

public sealed record LessonCmsDetailDto(
    Guid Id,
    Guid ModuleId,
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    string? ContentJson,
    int Position,
    PublicationStatus Status,
    LessonReviewStatus ReviewStatus,
    string? ReviewComment,
    DateTimeOffset? SubmittedForReviewAtUtc,
    Guid? ReviewedBy,
    DateTimeOffset? ReviewedAtUtc,
    Guid? PublishedRevisionId,
    bool IsDemoPreview,
    int Version);
