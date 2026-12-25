using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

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
