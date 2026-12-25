using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Authoring;
using static LangLab.Content.Application.Features.Curriculum.Cms.BlockTemplateMapping;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class CreateBlockTemplateCommandHandler(
    IBlockTemplates cmsRepository,
    IClock clock)
{
    public async Task<Outcome<CustomBlockTemplateDto>> HandleAsync(
        Guid actorUserId,
        SaveCustomBlockTemplateRequestDto request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var parsed = JsonDocument.Parse(request.BlockJson);
            if (parsed.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (DomainFailure)ValidationFailure.ForField("blockJson", "BlockJson must be a JSON object.");
            }
        }
        catch (JsonException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("blockJson", $"Invalid BlockJson: {ex.Message}");
        }

        try
        {
            var entity = CustomBlockTemplate.Create(
                request.Name,
                request.Description,
                request.Category,
                request.IconName,
                request.TargetLanguage,
                request.BlockJson,
                actorUserId,
                clock.UtcNow);

            await cmsRepository.AddCustomBlockTemplateAsync(entity, cancellationToken);
            await cmsRepository.SaveChangesAsync(cancellationToken);
            return MapTemplate(entity);
        }
        catch (ArgumentException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("template", ex.Message);
        }
    }
}
