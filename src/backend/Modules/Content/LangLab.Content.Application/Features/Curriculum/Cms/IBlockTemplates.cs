using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public interface IBlockTemplates : ICmsChanges
{
    Task<IReadOnlyList<CustomBlockTemplate>> GetCustomBlockTemplatesAsync(string? targetLanguage, CancellationToken cancellationToken = default);
    Task<CustomBlockTemplate?> FindCustomBlockTemplateByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddCustomBlockTemplateAsync(CustomBlockTemplate template, CancellationToken cancellationToken = default);
    Task RemoveCustomBlockTemplateAsync(CustomBlockTemplate template, CancellationToken cancellationToken = default);
}
