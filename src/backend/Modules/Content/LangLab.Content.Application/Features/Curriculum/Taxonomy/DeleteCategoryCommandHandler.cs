using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class DeleteCategoryCommandHandler(ITaxonomyRepository repository)
{
    public async Task<Outcome<bool>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        var existing = await repository.FindCategoryByIdAsync(id, ct);
        if (existing is null)
        {
            return (DomainFailure)new NotFoundFailure("Taxonomy.CategoryNotFound", "Category not found.");
        }

        await repository.RemoveCategoryAsync(existing, ct);
        await repository.SaveChangesAsync(ct);
        return true;
    }
}
