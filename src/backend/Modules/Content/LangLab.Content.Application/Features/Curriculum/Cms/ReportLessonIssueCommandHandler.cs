using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class ReportLessonIssueCommandHandler(
    IContentIssues repository,
    IClock clock)
{
    public async Task<Outcome<ContentIssueReportDto>> HandleAsync(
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
}
