using LangLab.Content.Domain.Entities;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

internal static class MediaAssetMapping
{
    internal static MediaAssetDto Map(MediaAsset a) => new(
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
}
