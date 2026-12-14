using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class MediaAsset : Entity<Guid>
{
    public string StorageKey { get; private set; } = string.Empty;
    public string? ImageBase64 { get; private set; }
    public string PublicUrl { get; private set; } = string.Empty;
    public string FileName { get; private set; } = string.Empty;
    public string MimeType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public string Sha256 { get; private set; } = string.Empty;
    public MediaAssetKind Kind { get; private set; }
    public string? AltText { get; private set; }
    public string? Language { get; private set; }
    public string? TranscriptText { get; private set; }
    public string? SubtitlesVtt { get; private set; }
    public MediaScanStatus ScanStatus { get; private set; } = MediaScanStatus.Clean;
    public Guid? UploadedBy { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private MediaAsset() { }

    public static MediaAsset Create(
        Guid id,
        string storageKey,
        string publicUrl,
        string fileName,
        string mimeType,
        long sizeBytes,
        string sha256,
        MediaAssetKind kind,
        string? altText,
        string? language,
        string? transcriptText,
        string? subtitlesVtt,
        MediaScanStatus scanStatus,
        Guid? uploadedBy,
        DateTimeOffset createdAtUtc,
        string? imageBase64 = null)
    {
        return new MediaAsset
        {
            Id = id == Guid.Empty ? Guid.CreateVersion7() : id,
            StorageKey = storageKey.Trim(),
            ImageBase64 = imageBase64,
            PublicUrl = publicUrl.Trim(),
            FileName = fileName.Trim(),
            MimeType = mimeType.Trim().ToLowerInvariant(),
            SizeBytes = Math.Max(0, sizeBytes),
            Sha256 = sha256.Trim().ToLowerInvariant(),
            Kind = kind,
            AltText = string.IsNullOrWhiteSpace(altText) ? null : altText.Trim(),
            Language = string.IsNullOrWhiteSpace(language) ? null : language.Trim().ToLowerInvariant(),
            TranscriptText = string.IsNullOrWhiteSpace(transcriptText) ? null : transcriptText.Trim(),
            SubtitlesVtt = string.IsNullOrWhiteSpace(subtitlesVtt) ? null : subtitlesVtt.Trim(),
            ScanStatus = scanStatus,
            UploadedBy = uploadedBy,
            CreatedAtUtc = createdAtUtc
        };
    }

    public void UpdateMetadata(
        string? altText,
        string? language,
        string? transcriptText,
        string? subtitlesVtt)
    {
        AltText = string.IsNullOrWhiteSpace(altText) ? null : altText.Trim();
        Language = string.IsNullOrWhiteSpace(language) ? null : language.Trim().ToLowerInvariant();
        TranscriptText = string.IsNullOrWhiteSpace(transcriptText) ? null : transcriptText.Trim();
        SubtitlesVtt = string.IsNullOrWhiteSpace(subtitlesVtt) ? null : subtitlesVtt.Trim();
    }
}
