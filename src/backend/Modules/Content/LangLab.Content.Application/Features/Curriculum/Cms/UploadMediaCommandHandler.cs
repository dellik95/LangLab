using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Features.Curriculum.Cms.MediaAssetMapping;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class UploadMediaCommandHandler(
    IMediaLibrary repository,
    IMediaStorageService storage,
    IClock clock)
{
    public async Task<Outcome<MediaAssetDto>> HandleAsync(
        byte[] fileBytes,
        string fileName,
        string? contentType,
        string? altText,
        string? language,
        string? transcriptText,
        string? subtitlesVtt,
        Guid uploadedBy,
        CancellationToken cancellationToken = default)
    {
        var safeFileName = Path.GetFileName(string.IsNullOrWhiteSpace(fileName) ? "upload.bin" : fileName.Trim());
        var scan = MagicByteMediaScanner.Scan(fileBytes, safeFileName, contentType);
        if (!scan.IsSafe)
        {
            return (DomainFailure)ValidationFailure.ForField(
                "file",
                scan.RejectionReason ?? "Invalid media file.",
                ContentErrorCodes.MediaInvalidFile);
        }

        var id = Guid.CreateVersion7();
        var ext = ExtensionForMime(scan.DetectedMimeType);
        var storageKey = $"{clock.UtcNow:yyyy/MM}/{id:N}{ext}";

        string? imageBase64 = null;
        if (scan.Kind == MediaAssetKind.Image)
        {
            imageBase64 = Convert.ToBase64String(fileBytes);
        }
        else
        {
            using var stream = new MemoryStream(fileBytes, writable: false);
            await storage.SaveAsync(storageKey, stream, scan.DetectedMimeType, cancellationToken);
        }

        var asset = MediaAsset.Create(
            id: id,
            storageKey: storageKey,
            publicUrl: $"/api/media/{id}",
            fileName: safeFileName,
            mimeType: scan.DetectedMimeType,
            sizeBytes: fileBytes.LongLength,
            sha256: scan.Sha256,
            kind: scan.Kind,
            altText: altText,
            language: language,
            transcriptText: transcriptText,
            subtitlesVtt: subtitlesVtt,
            scanStatus: MediaScanStatus.Clean,
            uploadedBy: uploadedBy,
            createdAtUtc: clock.UtcNow,
            imageBase64: imageBase64);

        try
        {
            await repository.AddMediaAssetAsync(asset, cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // A lost commit acknowledgement must never destroy the file behind a live URL.
            if (imageBase64 == null && !await repository.IsPersistedAsync(asset.Id, CancellationToken.None))
                await storage.DeleteAsync(storageKey, CancellationToken.None);
            throw;
        }

        return Map(asset);
    }

    private static string ExtensionForMime(string mime) => mime switch
    {
        "image/png" => ".png",
        "image/jpeg" => ".jpg",
        "image/webp" => ".webp",
        "audio/mpeg" => ".mp3",
        "audio/wav" => ".wav",
        "audio/ogg" => ".ogg",
        "audio/webm" => ".webm",
        "application/pdf" => ".pdf",
        _ => ".bin"
    };
}
