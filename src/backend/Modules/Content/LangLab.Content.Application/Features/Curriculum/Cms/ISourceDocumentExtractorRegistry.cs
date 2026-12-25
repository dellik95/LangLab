using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public interface ISourceDocumentExtractorRegistry
{
    bool CanHandle(string fileName);
    Task<SourceDocumentExtraction> ExtractAsync(
        byte[] bytes,
        string fileName,
        CancellationToken cancellationToken = default);
}
