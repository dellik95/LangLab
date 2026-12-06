using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Cms;

public sealed class ContentIssuesHandler(
    ICmsRepository repository,
    IClock clock)
{
    public async Task<Outcome<ContentIssueReportDto>> ReportLessonIssueAsync(
        Guid lessonId,
        ReportContentIssueRequest request,
        Guid studentUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length < 5)
        {
            return (DomainFailure)ValidationFailure.ForField("description", "Please describe the issue (at least 5 characters).");
        }

        var ctx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (ctx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var (lesson, _, course) = ctx.Value;
        var report = ContentIssueReport.Create(
            lesson.Id,
            course.TargetLanguage.Value,
            studentUserId,
            request.Category,
            request.Description,
            clock.UtcNow);

        await repository.AddIssueReportAsync(report, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return new ContentIssueReportDto(
            report.Id,
            report.LessonId,
            lesson.Title,
            course.Title,
            report.TargetLanguage,
            report.ReportedBy,
            report.Category,
            report.Description,
            report.Status.ToString(),
            report.ResolvedBy,
            report.ResolutionNote,
            report.ResolvedAtUtc,
            report.CreatedAtUtc);
    }

    public async Task<ContentIssueReportsPageDto> QueryIssuesAsync(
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
                x.Report.CreatedAtUtc)).ToArray(),
            totalCount,
            safePage,
            safePageSize);
    }

    public async Task<Outcome<ContentIssueReportDto>> UpdateIssueStatusAsync(
        Guid issueId,
        UpdateContentIssueStatusRequest request,
        Guid adminUserId,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<ContentIssueStatus>(request.Status, ignoreCase: true, out var parsedStatus))
        {
            return (DomainFailure)ValidationFailure.ForField("status", "Status must be Open, InProgress, Resolved, or Dismissed.");
        }

        var report = await repository.FindIssueReportByIdAsync(issueId, cancellationToken);
        if (report is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.ContentIssueNotFound, "Content issue report not found.");
        }

        report.UpdateStatus(parsedStatus, adminUserId, request.ResolutionNote, clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);

        var ctx = await repository.FindLessonWithContextAsync(report.LessonId, cancellationToken);
        return new ContentIssueReportDto(
            report.Id,
            report.LessonId,
            ctx?.Lesson.Title ?? string.Empty,
            ctx?.Course.Title ?? string.Empty,
            report.TargetLanguage,
            report.ReportedBy,
            report.Category,
            report.Description,
            report.Status.ToString(),
            report.ResolvedBy,
            report.ResolutionNote,
            report.ResolvedAtUtc,
            report.CreatedAtUtc);
    }

    public Task<ContentHealthSummaryDto> GetHealthSummaryAsync(
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var cleanLang = string.IsNullOrWhiteSpace(targetLanguage) || string.Equals(targetLanguage, "all", StringComparison.OrdinalIgnoreCase)
            ? null
            : targetLanguage.Trim().ToLowerInvariant();
        return repository.ComputeContentHealthAsync(cleanLang, cancellationToken);
    }
}
