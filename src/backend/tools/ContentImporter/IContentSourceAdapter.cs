using LangLab.Content.Domain.Entities;

namespace LangLab.ContentImporter;

public interface IContentSourceAdapter
{
    string AdapterName { get; }
    Task<IReadOnlyList<ImportedCourseInput>> ReadAsync(
        string sourcePath,
        string targetLanguage,
        CancellationToken cancellationToken = default);
}
