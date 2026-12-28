using System.Text.Json;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed record ContentIssueAttachmentDto(
    Guid MediaId,
    string Url,
    string FileName,
    string MimeType,
    long SizeBytes);

public sealed record ReportContentIssueRequest(
    string Category,
    string Description,
    IReadOnlyList<Guid>? AttachmentMediaIds = null);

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
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<ContentIssueAttachmentDto>? Attachments = null);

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

internal static class ContentIssueAttachments
{
    public const int MaxAttachmentsPerReport = 4;
    public const int MaxDescriptionLength = 4000;
    public const long MaxScreenshotSizeBytes = 5 * 1024 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string Serialize(IReadOnlyList<ContentIssueAttachmentDto> attachments) =>
        attachments.Count == 0 ? "[]" : JsonSerializer.Serialize(attachments, JsonOptions);

    public static IReadOnlyList<ContentIssueAttachmentDto> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Trim() == "[]")
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<ContentIssueAttachmentDto[]>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
