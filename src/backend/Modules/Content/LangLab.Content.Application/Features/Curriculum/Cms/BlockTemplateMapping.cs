using LangLab.Content.Domain.Authoring;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

internal static class BlockTemplateMapping
{
    internal static CustomBlockTemplateDto MapTemplate(CustomBlockTemplate t) => new(
        t.Id,
        t.Name,
        t.Description,
        t.Category,
        t.IconName,
        t.TargetLanguage,
        t.BlockJson,
        t.CreatedAtUtc,
        t.UpdatedAtUtc);
}
