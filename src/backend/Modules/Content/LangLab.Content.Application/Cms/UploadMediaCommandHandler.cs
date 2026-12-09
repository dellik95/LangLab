using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Cms.MediaAssetMapping;

namespace LangLab.Content.Application.Cms;

public sealed class UploadMediaCommandHandler(
    ICmsRepository repository,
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

        await using var ms = new MemoryStream(fileBytes, writable: false);
        await storage.SaveAsync(storageKey, ms, scan.DetectedMimeType, cancellationToken);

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
            createdAtUtc: clock.UtcNow);

        await repository.AddMediaAssetAsync(asset, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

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
