using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using LangLab.Content.Application.Features.Curriculum.Cms;
using LangLab.Content.Domain.Authoring;

namespace LangLab.Content.Infrastructure.Ingestion;

/// <summary>
/// Extracts text runs from PDF content streams (both uncompressed and FlateDecode ZLib streams)
/// without external dependencies, providing clear guidance for scanned image-only PDFs.
/// </summary>
public sealed partial class PdfDocumentExtractor : ISourceDocumentExtractor
{
    public IReadOnlyCollection<string> SupportedExtensions { get; } = [".pdf"];

    public Task<SourceDocumentExtraction> ExtractAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        using var ms = new MemoryStream();
        content.CopyTo(ms);
        var rawBytes = ms.ToArray();
        var rawLatin1 = Encoding.Latin1.GetString(rawBytes);

        var pageCount = Math.Max(1, PageMarkerRegex().Matches(rawLatin1).Count);
        var extracted = new StringBuilder();
        var warnings = new List<string>();

        // 1. Inspect stream ... endstream blocks (decompressing FlateDecode if needed)
        foreach (Match match in StreamBlockRegex().Matches(rawLatin1))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var dictPrefix = match.Groups[1].Value;
            var startIdx = match.Groups[2].Index;
            var length = match.Groups[2].Length;

            if (length <= 0 || startIdx + length > rawBytes.Length) continue;

            string streamText;
            if (dictPrefix.Contains("/FlateDecode", StringComparison.OrdinalIgnoreCase))
            {
                if (!TryInflatePdfStream(rawBytes, startIdx, length, out streamText))
                {
                    continue;
                }
            }
            else
            {
                streamText = Encoding.Latin1.GetString(rawBytes, startIdx, length);
            }

            AppendPdfTextOperators(streamText, extracted);
            if (extracted.Length > SourceDocumentExtractorRegistry.MaxExtractedCharacters)
            {
                break;
            }
        }

        // 2. Fallback: scan top-level uncompressed BT..ET blocks if no stream blocks yielded text
        if (extracted.Length == 0)
        {
            AppendPdfTextOperators(rawLatin1, extracted);
        }

        var clean = MultiSpaceRegex().Replace(extracted.ToString(), " ").Trim();
        if (clean.Length < 20)
        {
            warnings.Add("Very little selectable text was found in this PDF (it may be a scanned image PDF or use custom CMap fonts). You can also paste key notes manually.");
        }

        var truncated = clean.Length > SourceDocumentExtractorRegistry.MaxExtractedCharacters;
        if (truncated) clean = clean[..SourceDocumentExtractorRegistry.MaxExtractedCharacters];

        return Task.FromResult(new SourceDocumentExtraction(
            fileName,
            "pdf",
            pageCount,
            "pages",
            clean,
            clean.Length,
            truncated,
            warnings));
    }

    private static bool TryInflatePdfStream(byte[] rawBytes, int offset, int length, out string text)
    {
        text = string.Empty;
        try
        {
            // Trim leading CR/LF right after 'stream'
            var start = offset;
            var end = offset + length;
            while (start < end && (rawBytes[start] == '\r' || rawBytes[start] == '\n')) start++;
            while (end > start && (rawBytes[end - 1] == '\r' || rawBytes[end - 1] == '\n')) end--;
            if (end <= start) return false;

            using var compressed = new MemoryStream(rawBytes, start, end - start, writable: false);
            using var zlib = new ZLibStream(compressed, CompressionMode.Decompress);
            using var output = new MemoryStream();
            zlib.CopyTo(output);
            text = Encoding.Latin1.GetString(output.ToArray());
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void AppendPdfTextOperators(string contentStream, StringBuilder target)
    {
        foreach (Match bt in TextBlockRegex().Matches(contentStream))
        {
            var block = bt.Value;
            foreach (Match op in PdfLiteralStringRegex().Matches(block))
            {
                var unescaped = UnescapePdfLiteral(op.Groups[1].Value);
                if (!string.IsNullOrWhiteSpace(unescaped))
                {
                    target.Append(unescaped).Append(' ');
                }
            }
            target.AppendLine();
        }
    }

    private static string UnescapePdfLiteral(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        var sb = new StringBuilder(raw.Length);
        for (var i = 0; i < raw.Length; i++)
        {
            if (raw[i] == '\\' && i + 1 < raw.Length)
            {
                i++;
                sb.Append(raw[i] switch
                {
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    '(' => '(',
                    ')' => ')',
                    '\\' => '\\',
                    _ => raw[i]
                });
            }
            else if (raw[i] >= 32 || raw[i] == '\n')
            {
                sb.Append(raw[i]);
            }
        }
        return sb.ToString();
    }

    [GeneratedRegex(@"/Type\s*/Page\b", RegexOptions.CultureInvariant)]
    private static partial Regex PageMarkerRegex();

    [GeneratedRegex(@"<<([^>]{0,600})>>\s*stream\r?\n([\s\S]*?)endstream", RegexOptions.CultureInvariant)]
    private static partial Regex StreamBlockRegex();

    [GeneratedRegex(@"BT[\s\S]*?ET", RegexOptions.CultureInvariant)]
    private static partial Regex TextBlockRegex();

    [GeneratedRegex(@"\(((?:\\.|[^\\()])+)\)", RegexOptions.CultureInvariant)]
    private static partial Regex PdfLiteralStringRegex();

    [GeneratedRegex(@"[ \t]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex MultiSpaceRegex();
}
