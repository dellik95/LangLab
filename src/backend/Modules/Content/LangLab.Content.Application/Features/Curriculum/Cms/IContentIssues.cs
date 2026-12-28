using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public interface IContentIssues : ILessonContext, ICmsChanges
{
    Task AddIssueReportAsync(ContentIssueReport report, CancellationToken cancellationToken = default);
    Task<ContentIssueReport?> FindIssueReportByIdAsync(Guid issueId, CancellationToken cancellationToken = default);
    Task AddIssueAttachmentAsync(ContentIssueAttachment attachment, CancellationToken cancellationToken = default);
    Task<ContentIssueAttachment?> FindIssueAttachmentByIdAsync(Guid attachmentId, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<(ContentIssueReport Report, string LessonTitle, string CourseTitle)> Items, int TotalCount)> QueryIssueReportsAsync(
        ContentIssueStatus? status,
        string? targetLanguage,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<ContentHealthSummaryDto> ComputeContentHealthAsync(string? targetLanguage, CancellationToken cancellationToken = default);
}
