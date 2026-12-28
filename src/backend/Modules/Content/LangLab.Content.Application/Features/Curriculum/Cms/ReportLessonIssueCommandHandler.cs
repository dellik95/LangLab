using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class ReportLessonIssueCommandHandler(
    IContentIssues repository,
    IClock clock,
    IMediaLibrary? mediaLibrary = null)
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
                $"At most {ContentIssueAttachments.MaxAttachmentsPerReport} screenshots can be attached.");
        }

        var ctx = await repository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (ctx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var attachments = new List<ContentIssueAttachmentDto>(attachmentIds.Length);
        if (attachmentIds.Length > 0)
        {
            if (mediaLibrary is null)
            {
                return (DomainFailure)ValidationFailure.ForField("attachmentMediaIds", "Screenshot attachments are unavailable.");
            }

            foreach (var mediaId in attachmentIds)
            {
                var asset = await mediaLibrary.FindMediaAssetByIdAsync(mediaId, cancellationToken);
                if (asset is null || asset.Kind != MediaAssetKind.Image)
                {
                    return (DomainFailure)ValidationFailure.ForField(
                        "attachmentMediaIds",
                        "One or more attached screenshots could not be found or are not valid images.");
                }

                attachments.Add(new ContentIssueAttachmentDto(
                    asset.Id,
                    asset.PublicUrl,
                    asset.FileName,
                    asset.MimeType,
                    asset.SizeBytes));
            }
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
