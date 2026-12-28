using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using LangLab.Content.Application.Features.Curriculum.Cms;
using LangLab.Content.Domain.Authoring;

namespace LangLab.Content.Infrastructure.Ingestion;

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
