using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class UpdateIssueStatusCommandHandler(
    IContentIssues repository,
    IClock clock)
{
    public async Task<Outcome<ContentIssueReportDto>> HandleAsync(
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
            report.CreatedAtUtc,
            ContentIssueAttachments.Deserialize(report.AttachmentsJson));
    }
}
