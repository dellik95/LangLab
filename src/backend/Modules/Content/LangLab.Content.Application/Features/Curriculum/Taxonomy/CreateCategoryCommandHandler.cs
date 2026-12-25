using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Taxonomy;

namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class CreateCategoryCommandHandler(
    ITaxonomyRepository repository,
    IClock clock)
{
    public async Task<Outcome<ContentCategoryDto>> HandleAsync(CreateCategoryRequest request, CancellationToken ct = default)
    {
        ContentCategory entity;
        try
        {
            entity = ContentCategory.Create(request.Name, request.Slug, request.Description, request.DisplayOrder, clock.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("name", ex.Message);
        }

        var existing = await repository.FindCategoryBySlugAsync(entity.Slug, ct);
        if (existing is not null)
        {
            return new ContentCategoryDto(existing.Id, existing.Slug, existing.Name, existing.Description, existing.DisplayOrder, 0);
        }

        await repository.AddCategoryAsync(entity, ct);
        await repository.SaveChangesAsync(ct);
        return new ContentCategoryDto(entity.Id, entity.Slug, entity.Name, entity.Description, entity.DisplayOrder, 0);
    }
}
