using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class DeleteBlockTemplateCommandHandler(IBlockTemplates cmsRepository)
{
    public async Task<Outcome<bool>> HandleAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var existing = await cmsRepository.FindCustomBlockTemplateByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return (DomainFailure)new NotFoundFailure("Cms.BlockTemplateNotFound", "Block template was not found.");
        }

        await cmsRepository.RemoveCustomBlockTemplateAsync(existing, cancellationToken);
        await cmsRepository.SaveChangesAsync(cancellationToken);
        return true;
    }
}
