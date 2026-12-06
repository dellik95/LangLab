using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using LangLab.Content.Application.Cms;
using LangLab.Content.Domain.Authoring;

namespace LangLab.Content.Infrastructure.Ingestion;

/// <summary>
/// Composite / Strategy registry that dispatches uploaded presentations, Word documents,
/// PDFs, and Markdown/text notes to specialized zero-dependency extractors with security guards.
/// </summary>
public sealed class SourceDocumentExtractorRegistry(
    IEnumerable<ISourceDocumentExtractor> extractors) : ISourceDocumentExtractorRegistry
{
    public const long MaxSourceFileBytes = 15 * 1024 * 1024; // 15 MB
    public const int MaxExtractedCharacters = 40_000;

    private readonly IReadOnlyList<ISourceDocumentExtractor> _extractors = extractors.ToArray();

    public bool CanHandle(string fileName)
    {
        var ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        return _extractors.Any(e => e.SupportedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase));
    }

    public async Task<SourceDocumentExtraction> ExtractAsync(
        byte[] bytes,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        if (bytes.Length == 0)
        {
            throw new InvalidOperationException("Uploaded file is empty.");
        }

        if (bytes.Length > MaxSourceFileBytes)
        {
            throw new InvalidOperationException("Uploaded file exceeds the 15 MB safety limit.");
        }

        var ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        var extractor = _extractors.FirstOrDefault(
            e => e.SupportedExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase));

        if (extractor is null)
        {
            throw new InvalidOperationException(
                $"Unsupported file type '{ext}'. Supported formats: .pptx, .docx, .pdf, .md, .txt, .csv, .json.");
        }

        // Magic-byte validation for binary containers
        if (ext is ".pptx" or ".docx")
        {
            if (bytes.Length < 4 || bytes[0] != 0x50 || bytes[1] != 0x4B)
            {
                throw new InvalidOperationException($"File '{fileName}' does not have a valid OpenXML ZIP signature.");
            }
        }
        else if (ext == ".pdf")
        {
            if (bytes.Length < 5 || bytes[0] != '%' || bytes[1] != 'P' || bytes[2] != 'D' || bytes[3] != 'F' || bytes[4] != '-')
            {
                throw new InvalidOperationException($"File '{fileName}' does not have a valid %PDF- signature.");
            }
        }

        await using var ms = new MemoryStream(bytes, writable: false);
        return await extractor.ExtractAsync(ms, fileName ?? string.Empty, cancellationToken);
    }
}

/// <summary>
/// Extracts slide titles, bullet text, and speaker notes from PowerPoint (.pptx) OpenXML archives
/// in strict numeric slide order, with ZIP-bomb entry size guards.
/// </summary>
public sealed partial class PptxDocumentExtractor : ISourceDocumentExtractor
{
    private const long MaxUncompressedEntryBytes = 4 * 1024 * 1024;
    private static readonly XNamespace DrawingMl = "http://schemas.openxmlformats.org/drawingml/2006/main";

    public IReadOnlyCollection<string> SupportedExtensions { get; } = [".pptx"];

    public Task<SourceDocumentExtraction> ExtractAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var sb = new StringBuilder();
        var warnings = new List<string>();
        var slideCount = 0;

        using var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);

        var slideEntries = archive.Entries
            .Select(e => (Entry: e, Match: SlideEntryRegex().Match(e.FullName)))
            .Where(x => x.Match.Success)
            .Select(x => (x.Entry, Number: int.Parse(x.Match.Groups[1].Value)))
            .OrderBy(x => x.Number)
            .ToArray();

        var notesMap = archive.Entries
            .Select(e => (Entry: e, Match: NotesEntryRegex().Match(e.FullName)))
            .Where(x => x.Match.Success)
            .ToDictionary(x => int.Parse(x.Match.Groups[1].Value), x => x.Entry);

        foreach (var (entry, number) in slideEntries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry.Length > MaxUncompressedEntryBytes)
            {
                warnings.Add($"Slide {number} skipped (exceeded safety size threshold).");
                continue;
            }

            slideCount++;
            var slideText = ExtractDrawingMlText(entry);
            sb.AppendLine($"--- Slide {number} ---");
            if (!string.IsNullOrWhiteSpace(slideText))
            {
                sb.AppendLine(slideText);
            }

            if (notesMap.TryGetValue(number, out var notesEntry) && notesEntry.Length <= MaxUncompressedEntryBytes)
            {
                var notesText = ExtractDrawingMlText(notesEntry);
                if (!string.IsNullOrWhiteSpace(notesText))
                {
                    sb.AppendLine($"[Speaker Notes]: {notesText}");
                }
            }

            sb.AppendLine();
            if (sb.Length > SourceDocumentExtractorRegistry.MaxExtractedCharacters)
            {
                break;
            }
        }

        if (slideCount == 0)
        {
            warnings.Add("No slides were found inside this PPTX archive.");
        }

        var (finalText, truncated) = Truncate(sb.ToString());
        return Task.FromResult(new SourceDocumentExtraction(
            fileName,
            "pptx",
            slideCount,
            "slides",
            finalText,
            finalText.Length,
            truncated,
            warnings));
    }

    private static string ExtractDrawingMlText(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        var paragraphs = doc.Descendants(DrawingMl + "p")
            .Select(p => string.Concat(p.Descendants(DrawingMl + "t").Select(t => t.Value)).Trim())
            .Where(line => !string.IsNullOrWhiteSpace(line));
        return string.Join(Environment.NewLine, paragraphs);
    }

    private static (string Text, bool Truncated) Truncate(string raw)
    {
        var clean = raw.Trim();
        if (clean.Length <= SourceDocumentExtractorRegistry.MaxExtractedCharacters)
        {
            return (clean, false);
        }

        return (clean[..SourceDocumentExtractorRegistry.MaxExtractedCharacters], true);
    }

    [GeneratedRegex(@"^ppt/slides/slide(\d+)\.xml$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SlideEntryRegex();

    [GeneratedRegex(@"^ppt/notesSlides/notesSlide(\d+)\.xml$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotesEntryRegex();
}

/// <summary>
/// Extracts headings, paragraphs, and table cells from Word (.docx) OpenXML archives.
/// </summary>
public sealed class DocxDocumentExtractor : ISourceDocumentExtractor
{
    private const long MaxDocumentXmlBytes = 10 * 1024 * 1024;
    private static readonly XNamespace WordMl = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    public IReadOnlyCollection<string> SupportedExtensions { get; } = [".docx"];

    public Task<SourceDocumentExtraction> ExtractAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var sb = new StringBuilder();
        var warnings = new List<string>();
        var paragraphCount = 0;

        using var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
        var entry = archive.GetEntry("word/document.xml");
        if (entry is null)
        {
            warnings.Add("Missing word/document.xml inside DOCX archive.");
        }
        else if (entry.Length > MaxDocumentXmlBytes)
        {
            warnings.Add("DOCX body XML exceeded safety size threshold.");
        }
        else
        {
            using var stream = entry.Open();
            var doc = XDocument.Load(stream);
            foreach (var p in doc.Descendants(WordMl + "p"))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var text = string.Concat(p.Descendants(WordMl + "t").Select(t => t.Value)).Trim();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    paragraphCount++;
                    sb.AppendLine(text);
                    if (sb.Length > SourceDocumentExtractorRegistry.MaxExtractedCharacters)
                    {
                        break;
                    }
                }
            }
        }

        var clean = sb.ToString().Trim();
        var truncated = clean.Length > SourceDocumentExtractorRegistry.MaxExtractedCharacters;
        if (truncated) clean = clean[..SourceDocumentExtractorRegistry.MaxExtractedCharacters];

        return Task.FromResult(new SourceDocumentExtraction(
            fileName,
            "docx",
            paragraphCount,
            "paragraphs",
            clean,
            clean.Length,
            truncated,
            warnings));
    }
}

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

/// <summary>
/// Extracts plain UTF-8 text from Markdown (.md), plain text (.txt), CSV, and JSON files.
/// </summary>
public sealed class PlainTextDocumentExtractor : ISourceDocumentExtractor
{
    public IReadOnlyCollection<string> SupportedExtensions { get; } = [".md", ".txt", ".csv", ".json"];

    public async Task<SourceDocumentExtraction> ExtractAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        using var reader = new StreamReader(content, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var raw = await reader.ReadToEndAsync(cancellationToken);
        var clean = raw.Trim();
        var lineCount = clean.Split('\n').Length;
        var truncated = clean.Length > SourceDocumentExtractorRegistry.MaxExtractedCharacters;
        if (truncated) clean = clean[..SourceDocumentExtractorRegistry.MaxExtractedCharacters];

        return new SourceDocumentExtraction(
            fileName,
            Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant(),
            lineCount,
            "lines",
            clean,
            clean.Length,
            truncated,
            []);
    }
}
