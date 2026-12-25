using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using LangLab.Content.Application.Features.Curriculum.Cms;
using LangLab.Content.Domain.Authoring;

namespace LangLab.Content.Infrastructure.Ingestion;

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
