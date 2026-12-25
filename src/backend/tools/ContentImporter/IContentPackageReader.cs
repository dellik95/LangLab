using LangLab.Content.Application.Features.Curriculum.Import;
using LangLab.Content.Domain.Entities;

namespace LangLab.ContentImporter;

public interface IContentPackageReader
{
    string SourceName { get; }
    Task<IReadOnlyList<ImportedCourseInput>> ReadAsync(
        string sourcePath,
        string targetLanguage,
        CancellationToken cancellationToken = default);
}
