using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class UploadIssueScreenshotCommandHandler(
    IContentIssues issuesRepository,
    IMediaLibrary mediaLibrary,
    IClock clock)
{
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
        var ext = scan.DetectedMimeType switch
        {
            "image/png" => ".png",
            "image/jpeg" => ".jpg",
            "image/webp" => ".webp",
            "image/gif" => ".gif",
            _ => ".png"
        };
        var storageKey = $"issue-attachments/{clock.UtcNow:yyyy/MM}/{id:N}{ext}";
        var publicUrl = $"/api/media/{id}";

        var asset = MediaAsset.Create(
            id: id,
            storageKey: storageKey,
            publicUrl: publicUrl,
            fileName: safeFileName,
            mimeType: scan.DetectedMimeType,
            sizeBytes: fileBytes.LongLength,
            sha256: scan.Sha256,
            kind: MediaAssetKind.Image,
            altText: $"Issue attachment for {lessonCtx.Value.Lesson.Title}",
            language: lessonCtx.Value.Course.TargetLanguage.Value,
            transcriptText: null,
            subtitlesVtt: null,
            scanStatus: MediaScanStatus.Clean,
            uploadedBy: uploadedBy,
            createdAtUtc: clock.UtcNow,
            imageBase64: Convert.ToBase64String(fileBytes));

        await mediaLibrary.AddMediaAssetAsync(asset, cancellationToken);
        await mediaLibrary.SaveChangesAsync(cancellationToken);

        return new ContentIssueAttachmentDto(
            asset.Id,
            asset.PublicUrl,
            asset.FileName,
            asset.MimeType,
            asset.SizeBytes);
    }
}
