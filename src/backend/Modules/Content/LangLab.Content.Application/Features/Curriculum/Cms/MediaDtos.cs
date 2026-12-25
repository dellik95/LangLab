using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed record MediaAssetDto(
    Guid Id,
    string PublicUrl,
    string FileName,
    string MimeType,
    long SizeBytes,
    string Sha256,
    string Kind,
    string? AltText,
    string? Language,
    string? TranscriptText,
    string? SubtitlesVtt,
    string ScanStatus,
    Guid? UploadedBy,
    DateTimeOffset CreatedAtUtc);

public sealed record MediaAssetsPageDto(
    IReadOnlyList<MediaAssetDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed record UpdateMediaMetadataRequest(
    string? AltText,
    string? Language,
    string? TranscriptText,
    string? SubtitlesVtt);
