using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed record MediaScanResult(
    bool IsSafe,
    string DetectedMimeType,
    MediaAssetKind Kind,
    string Sha256,
    string? RejectionReason);

public static partial class MagicByteMediaScanner
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    public static MediaScanResult Scan(byte[] bytes, string fileName, string? declaredContentType)
    {
        if (bytes.Length == 0)
        {
            return new MediaScanResult(false, "application/octet-stream", MediaAssetKind.Document, string.Empty, "File is empty.");
        }

        if (bytes.Length > MaxFileSizeBytes)
        {
            return new MediaScanResult(false, "application/octet-stream", MediaAssetKind.Document, string.Empty, "File exceeds maximum 10 MB limit.");
        }

        var ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        if (ext is ".svg" or ".html" or ".htm" or ".js" or ".exe" or ".dll" or ".bat" or ".ps1" or ".sh")
        {
            return new MediaScanResult(false, "application/octet-stream", MediaAssetKind.Document, string.Empty, $"File extension '{ext}' is blocked for security.");
        }

        var sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
        {
            return new MediaScanResult(true, "image/png", MediaAssetKind.Image, sha256, null);
        }

        // JPEG: FF D8 FF
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return new MediaScanResult(true, "image/jpeg", MediaAssetKind.Image, sha256, null);
        }

        // WEBP: RIFF....WEBP
        if (bytes.Length >= 12 && bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F'
            && bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P')
        {
            return new MediaScanResult(true, "image/webp", MediaAssetKind.Image, sha256, null);
        }

        // GIF: GIF87a or GIF89a
        if (bytes.Length >= 6 && bytes[0] == 'G' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == '8'
            && (bytes[4] == '7' || bytes[4] == '9') && bytes[5] == 'a')
        {
            return new MediaScanResult(true, "image/gif", MediaAssetKind.Image, sha256, null);
        }

        // WAV: RIFF....WAVE
        if (bytes.Length >= 12 && bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F'
            && bytes[8] == 'W' && bytes[9] == 'A' && bytes[10] == 'V' && bytes[11] == 'E')
        {
            return new MediaScanResult(true, "audio/wav", MediaAssetKind.Audio, sha256, null);
        }

        // MP3: ID3 or MPEG sync frame (FF FB / FF F3 / FF F2)
        if ((bytes.Length >= 3 && bytes[0] == 'I' && bytes[1] == 'D' && bytes[2] == '3')
            || (bytes.Length >= 2 && bytes[0] == 0xFF && (bytes[1] == 0xFB || bytes[1] == 0xF3 || bytes[1] == 0xF2)))
        {
            return new MediaScanResult(true, "audio/mpeg", MediaAssetKind.Audio, sha256, null);
        }

        // OGG: OggS
        if (bytes.Length >= 4 && bytes[0] == 'O' && bytes[1] == 'g' && bytes[2] == 'g' && bytes[3] == 'S')
        {
            return new MediaScanResult(true, "audio/ogg", MediaAssetKind.Audio, sha256, null);
        }

        // WebM: 1A 45 DF A3
        if (bytes.Length >= 4 && bytes[0] == 0x1A && bytes[1] == 0x45 && bytes[2] == 0xDF && bytes[3] == 0xA3)
        {
            return new MediaScanResult(true, "audio/webm", MediaAssetKind.Audio, sha256, null);
        }

        // PDF: %PDF-
        if (bytes.Length >= 5 && bytes[0] == '%' && bytes[1] == 'P' && bytes[2] == 'D' && bytes[3] == 'F' && bytes[4] == '-')
        {
            return new MediaScanResult(true, "application/pdf", MediaAssetKind.Document, sha256, null);
        }

        return new MediaScanResult(
            false,
            declaredContentType ?? "application/octet-stream",
            MediaAssetKind.Document,
            sha256,
            "Unsupported or mismatched file signature. Allowed formats: PNG, JPEG, WebP, MP3, WAV, OGG, WebM, PDF.");
    }
}

public static partial class LessonBlocksValidator
{
    [GeneratedRegex(@"/api/media/([0-9a-fA-F\-]{36})", RegexOptions.CultureInvariant)]
    private static partial Regex MediaUrlIdRegex();

    public static async Task<string?> ValidateAsync(
        string? contentJson,
        IMediaReferences cmsRepository,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(contentJson))
        {
            return null;
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(contentJson);
        }
        catch (JsonException ex)
        {
            return $"Invalid ContentJson: {ex.Message}";
        }

        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return "ContentJson root must be a JSON object.";
            }

            if (doc.RootElement.TryGetProperty("schema", out var schemaEl)
                && schemaEl.ValueKind == JsonValueKind.String)
            {
                var schema = schemaEl.GetString();
                if (!string.Equals(schema, "langlab.lesson.v2", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(schema, "langlab.handbook.v1", StringComparison.OrdinalIgnoreCase))
                {
                    return $"Unsupported handbook schema '{schema}'. Expected 'langlab.lesson.v2' or 'langlab.handbook.v1'.";
                }
            }

            if (!doc.RootElement.TryGetProperty("sections", out var sectionsEl)
                || sectionsEl.ValueKind != JsonValueKind.Array)
            {
                return "ContentJson must contain a 'sections' array.";
            }

            foreach (var sec in sectionsEl.EnumerateArray())
            {
                if (sec.ValueKind != JsonValueKind.Object)
                {
                    return "Each handbook section must be a JSON object.";
                }

                if (!sec.TryGetProperty("title", out var titleEl)
                    || titleEl.ValueKind != JsonValueKind.String
                    || string.IsNullOrWhiteSpace(titleEl.GetString()))
                {
                    return "Every handbook section must have a non-empty 'title'.";
                }

                if (sec.TryGetProperty("blocks", out var blocksEl) && blocksEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var blk in blocksEl.EnumerateArray())
                    {
                        if (blk.ValueKind != JsonValueKind.Object)
                        {
                            return "Each block inside a section must be a JSON object.";
                        }

                        if (blk.TryGetProperty("kind", out var kindEl) && kindEl.ValueKind == JsonValueKind.String)
                        {
                            var kind = kindEl.GetString();
                            if (!string.IsNullOrWhiteSpace(kind) && !LessonBlockKinds.Allowed.Contains(kind))
                            {
                                return $"Unsupported block kind '{kind}'.";
                            }
                        }
                    }
                }
            }
        }

        // Verify referenced /api/media/{guid} assets exist and passed scan
        var mediaIds = MediaUrlIdRegex()
            .Matches(contentJson)
            .Select(m => Guid.TryParse(m.Groups[1].Value, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

        if (mediaIds.Length > 0)
        {
            var assets = await cmsRepository.FindMediaAssetsByIdsAsync(mediaIds, cancellationToken);
            var assetMap = assets.ToDictionary(a => a.Id);
            foreach (var id in mediaIds)
            {
                if (!assetMap.TryGetValue(id, out var asset))
                {
                    return $"Referenced media asset '{id}' was not found.";
                }
                if (asset.ScanStatus != MediaScanStatus.Clean)
                {
                    return $"Referenced media asset '{id}' has not passed security scanning ({asset.ScanStatus}).";
                }
            }
        }

        return null;
    }
}
