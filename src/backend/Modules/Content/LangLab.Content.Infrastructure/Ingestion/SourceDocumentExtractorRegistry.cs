using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using LangLab.Content.Application.Features.Curriculum.Cms;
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
