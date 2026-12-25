using static LangLab.Content.Application.Features.Curriculum.Cms.BlockTemplateMapping;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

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
