using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class DeleteTagCommandHandler(ITaxonomyRepository repository)
{
    public async Task<Outcome<bool>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        var existing = await repository.FindTagByIdAsync(id, ct);
        if (existing is null)
        {
            return (DomainFailure)new NotFoundFailure("Taxonomy.TagNotFound", "Tag not found.");
        }

        await repository.RemoveTagAsync(existing, ct);
        await repository.SaveChangesAsync(ct);
        return true;
    }
}
