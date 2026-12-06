using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Cms;

public sealed class MediaLibraryHandler(
    ICmsRepository repository,
    IMediaStorageService storage,
    IClock clock)
{
    public async Task<Outcome<MediaAssetDto>> UploadAsync(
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

    public async Task<MediaAssetsPageDto> QueryAsync(
        string? search,
        string? kind,
        string? language,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 100);
        MediaAssetKind? parsedKind = Enum.TryParse<MediaAssetKind>(kind, ignoreCase: true, out var k) ? k : null;
        var cleanLang = string.IsNullOrWhiteSpace(language) || string.Equals(language, "all", StringComparison.OrdinalIgnoreCase)
            ? null
            : language.Trim().ToLowerInvariant();

        var (items, totalCount) = await repository.QueryMediaAssetsAsync(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            parsedKind,
            cleanLang,
            safePage,
            safePageSize,
            cancellationToken);

        return new MediaAssetsPageDto(items.Select(Map).ToArray(), totalCount, safePage, safePageSize);
    }

    public async Task<Outcome<(MediaAsset Asset, Stream Content)>> OpenStreamAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var asset = await repository.FindMediaAssetByIdAsync(id, cancellationToken);
        if (asset is null || asset.ScanStatus != MediaScanStatus.Clean)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.MediaAssetNotFound, "Media asset not found.");
        }

        var stream = await storage.OpenReadAsync(asset.StorageKey, cancellationToken);
        if (stream is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.MediaAssetNotFound, "Media binary not found in storage.");
        }

        return (asset, stream);
    }

    public async Task<Outcome<MediaAssetDto>> UpdateMetadataAsync(
        Guid id,
        UpdateMediaMetadataRequest request,
        CancellationToken cancellationToken = default)
    {
        var asset = await repository.FindMediaAssetByIdAsync(id, cancellationToken);
        if (asset is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.MediaAssetNotFound, "Media asset not found.");
        }

        asset.UpdateMetadata(request.AltText, request.Language, request.TranscriptText, request.SubtitlesVtt);
        await repository.SaveChangesAsync(cancellationToken);

        return Map(asset);
    }

    public async Task<CommandOutcome> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var asset = await repository.FindMediaAssetByIdAsync(id, cancellationToken);
        if (asset is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.MediaAssetNotFound, "Media asset not found.");
        }

        await storage.DeleteAsync(asset.StorageKey, cancellationToken);
        await repository.RemoveMediaAssetAsync(asset, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return Success.Value;
    }

    private static MediaAssetDto Map(MediaAsset a) => new(
        a.Id,
        a.PublicUrl,
        a.FileName,
        a.MimeType,
        a.SizeBytes,
        a.Sha256,
        a.Kind.ToString(),
        a.AltText,
        a.Language,
        a.TranscriptText,
        a.SubtitlesVtt,
        a.ScanStatus.ToString(),
        a.UploadedBy,
        a.CreatedAtUtc);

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
