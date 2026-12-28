using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class UploadIssueScreenshotCommandHandler(
    IContentIssues issuesRepository,
    IClock clock)
{
    public const string AttachmentUrlPrefix = "/api/content/issue-attachments/";

    public async Task<Outcome<ContentIssueAttachmentDto>> HandleAsync(
        Guid lessonId,
        byte[] fileBytes,
        string fileName,
        string? contentType,
        Guid uploadedBy,
        CancellationToken cancellationToken = default)
    {
        var lessonCtx = await issuesRepository.FindLessonWithContextAsync(lessonId, cancellationToken);
        if (lessonCtx is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        if (fileBytes.LongLength > ContentIssueAttachments.MaxScreenshotSizeBytes)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "file",
                "Image exceeds the 5 MB size limit.",
                ContentErrorCodes.MediaInvalidFile);
        }

        var safeFileName = Path.GetFileName(string.IsNullOrWhiteSpace(fileName) ? "image.png" : fileName.Trim());
        var scan = MagicByteMediaScanner.Scan(fileBytes, safeFileName, contentType);
        if (!scan.IsSafe || scan.Kind != MediaAssetKind.Image)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "file",
                scan.IsSafe
                    ? "Only PNG, JPEG, WebP, or GIF images are allowed."
                    : scan.RejectionReason ?? "Invalid image file.",
                ContentErrorCodes.MediaInvalidFile);
        }

        var id = Guid.CreateVersion7();
        var attachment = ContentIssueAttachment.Create(
            id: id,
            lessonId: lessonId,
            fileName: safeFileName,
            mimeType: scan.DetectedMimeType,
            sizeBytes: fileBytes.LongLength,
            sha256: scan.Sha256,
            contentBytes: fileBytes,
            uploadedBy: uploadedBy,
            createdAtUtc: clock.UtcNow);

        await issuesRepository.AddIssueAttachmentAsync(attachment, cancellationToken);
        await issuesRepository.SaveChangesAsync(cancellationToken);

        return new ContentIssueAttachmentDto(
            attachment.Id,
            $"{AttachmentUrlPrefix}{attachment.Id}",
            attachment.FileName,
            attachment.MimeType,
            attachment.SizeBytes);
    }
}
