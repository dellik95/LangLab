using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class QueryIssuesQueryHandler(IContentIssues repository)
{
    public async Task<ContentIssueReportsPageDto> HandleAsync(
        string? status,
        string? targetLanguage,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);
        ContentIssueStatus? parsedStatus = Enum.TryParse<ContentIssueStatus>(status, ignoreCase: true, out var s) ? s : null;
        var cleanLang = string.IsNullOrWhiteSpace(targetLanguage) || string.Equals(targetLanguage, "all", StringComparison.OrdinalIgnoreCase)
            ? null
            : targetLanguage.Trim().ToLowerInvariant();

        var (items, totalCount) = await repository.QueryIssueReportsAsync(
            parsedStatus,
            cleanLang,
            safePage,
            safePageSize,
            cancellationToken);

        return new ContentIssueReportsPageDto(
            items.Select(x => new ContentIssueReportDto(
                x.Report.Id,
                x.Report.LessonId,
                x.LessonTitle,
                x.CourseTitle,
                x.Report.TargetLanguage,
                x.Report.ReportedBy,
                x.Report.Category,
                x.Report.Description,
                x.Report.Status.ToString(),
                x.Report.ResolvedBy,
                x.Report.ResolutionNote,
                x.Report.ResolvedAtUtc,
                x.Report.CreatedAtUtc,
                ContentIssueAttachments.Deserialize(x.Report.AttachmentsJson))).ToArray(),
            totalCount,
            safePage,
            safePageSize);
    }
}
