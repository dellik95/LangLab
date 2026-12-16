using static LangLab.Content.Application.Cms.BlockTemplateMapping;

namespace LangLab.Content.Application.Cms;

public sealed class ListBlockTemplatesQueryHandler(IBlockTemplates cmsRepository)
{
    public async Task<IReadOnlyList<CustomBlockTemplateDto>> HandleAsync(
        string? targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var items = await cmsRepository.GetCustomBlockTemplatesAsync(targetLanguage, cancellationToken);
        return items.Select(MapTemplate).ToArray();
    }
}
