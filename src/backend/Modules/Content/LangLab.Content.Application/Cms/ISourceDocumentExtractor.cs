using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Cms;

public interface ISourceDocumentExtractor
{
    IReadOnlyCollection<string> SupportedExtensions { get; }
    Task<SourceDocumentExtraction> ExtractAsync(
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default);
}
