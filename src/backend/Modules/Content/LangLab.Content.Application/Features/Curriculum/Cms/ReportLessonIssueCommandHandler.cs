using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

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
        var description = (request.Description ?? string.Empty).Trim();
        if (description.Length < 5)
        {
            return (DomainFailure)ValidationFailure.ForField("description", "Please describe the issue (at least 5 characters).");
        }

        if (description.Length > ContentIssueAttachments.MaxDescriptionLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "description",
                $"Description must not exceed {ContentIssueAttachments.MaxDescriptionLength} characters.");
        }

        var attachmentIds = (request.AttachmentMediaIds ?? [])
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
        if (attachmentIds.Length > ContentIssueAttachments.MaxAttachmentsPerReport)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "attachmentMediaIds",
                $"At most {ContentIssueAttachments.MaxAttachmentsPerReport} images can be attached.");
        }

        var ctx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (ctx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var attachments = new List<ContentIssueAttachmentDto>(attachmentIds.Length);
        foreach (var attachmentId in attachmentIds)
        {
            var attachment = await repository.FindIssueAttachmentByIdAsync(attachmentId, cancellationToken);
            if (attachment is null)
            {
                return (DomainFailure)ValidationFailure.ForField(
                    "attachmentMediaIds",
                    "One or more attached images could not be found.");
            }

            attachments.Add(new ContentIssueAttachmentDto(
                attachment.Id,
                $"{UploadIssueScreenshotCommandHandler.AttachmentUrlPrefix}{attachment.Id}",
                attachment.FileName,
                attachment.MimeType,
                attachment.SizeBytes));
        }

        var (lesson, _, course) = ctx.Value;
        var report = ContentIssueReport.Create(
            lesson.Id,
            course.TargetLanguage.Value,
            studentUserId,
            request.Category,
            description,
            clock.UtcNow,
            ContentIssueAttachments.Serialize(attachments));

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
            report.CreatedAtUtc,
            attachments);
    }
}
