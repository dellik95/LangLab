using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using LangLab.Content.Application.Features.Curriculum.Cms;
using LangLab.Content.Domain.Authoring;

namespace LangLab.Content.Infrastructure.Ingestion;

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
