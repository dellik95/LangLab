using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Cms;

public sealed record ReorderLessonsRequest(IReadOnlyList<Guid> OrderedLessonIds);

public sealed record MoveLessonRequest(Guid TargetModuleId, int? Position = null);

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

public sealed record ReviewDecisionRequest(string? Comment);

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

public sealed record MediaAssetDto(
    Guid Id,
    string PublicUrl,
    string FileName,
    string MimeType,
    long SizeBytes,
    string Sha256,
    string Kind,
    string? AltText,
    string? Language,
    string? TranscriptText,
    string? SubtitlesVtt,
    string ScanStatus,
    Guid? UploadedBy,
    DateTimeOffset CreatedAtUtc);

public sealed record MediaAssetsPageDto(
    IReadOnlyList<MediaAssetDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record UpdateMediaMetadataRequest(
    string? AltText,
    string? Language,
    string? TranscriptText,
    string? SubtitlesVtt);

public sealed record CoursePackageLessonDto(
    string Slug,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    string? ContentJson,
    int Position,
    string Status,
    bool IsDemoPreview);

public sealed record CoursePackageModuleDto(
    string Title,
    string Summary,
    int Position,
    string Status,
    IReadOnlyList<CoursePackageLessonDto> Lessons);

public sealed record CoursePackageDto(
    string Schema,
    DateTimeOffset ExportedAtUtc,
    string Slug,
    string TargetLanguage,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Title,
    string Summary,
    string? CoverUrl,
    string Status,
    IReadOnlyList<CoursePackageModuleDto> Modules);

public sealed record ImportCoursePackageRequest(
    string PackageJson,
    bool DryRun = true);

public sealed record ContentImportDiffItemDto(
    string EntityType,
    string Key,
    string Action,
    string Details);

public sealed record ContentImportResultDto(
    Guid JobId,
    bool DryRun,
    string Status,
    string TargetLanguage,
    string CourseSlug,
    int ModulesToCreate,
    int ModulesToUpdate,
    int LessonsToCreate,
    int LessonsToUpdate,
    IReadOnlyList<ContentImportDiffItemDto> DiffItems,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors,
    DateTimeOffset CreatedAtUtc);

public sealed record ContentImportJobDto(
    Guid Id,
    string Kind,
    string AdapterName,
    string TargetLanguage,
    string Status,
    bool DryRun,
    string SummaryReportJson,
    string? ErrorLogJson,
    Guid? ExecutedBy,
    DateTimeOffset CreatedAtUtc);

public sealed record ReportContentIssueRequest(
    string Category,
    string Description);

public sealed record UpdateContentIssueStatusRequest(
    string Status,
    string? ResolutionNote);

public sealed record ContentIssueReportDto(
    Guid Id,
    Guid LessonId,
    string LessonTitle,
    string CourseTitle,
    string TargetLanguage,
    Guid ReportedBy,
    string Category,
    string Description,
    string Status,
    Guid? ResolvedBy,
    string? ResolutionNote,
    DateTimeOffset? ResolvedAtUtc,
    DateTimeOffset CreatedAtUtc);

public sealed record ContentIssueReportsPageDto(
    IReadOnlyList<ContentIssueReportDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record ContentHealthIssueItemDto(
    Guid LessonId,
    Guid CourseId,
    string CourseTitle,
    string LessonTitle,
    string TargetLanguage,
    IReadOnlyList<string> MissingFields);

public sealed record ContentHealthSummaryDto(
    string? TargetLanguage,
    int TotalCourses,
    int TotalLessons,
    int DraftLessons,
    int InReviewLessons,
    int ApprovedLessons,
    int PublishedLessons,
    int LessonsWithHandbookBlocks,
    int LessonsMissingContent,
    int OpenIssueReports,
    int MediaAssetsMissingAltOrTranscript,
    IReadOnlyList<ContentHealthIssueItemDto> AttentionItems);
