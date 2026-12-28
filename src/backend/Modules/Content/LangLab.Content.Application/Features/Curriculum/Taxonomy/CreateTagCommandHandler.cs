using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Taxonomy;

namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class CreateTagCommandHandler(
    ITaxonomyRepository repository,
    IClock clock)
{
    public async Task<Outcome<ContentTagDto>> HandleAsync(CreateTagRequest request, CancellationToken ct = default)
    {
        ContentTag entity;
        try
        {
            entity = ContentTag.Create(request.Name, request.Slug, clock.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return (DomainFailure)ValidationFailure.ForField("name", ex.Message);
        }

        var existing = await repository.FindTagBySlugAsync(entity.Slug, ct);
        if (existing is not null)
        {
            return new ContentTagDto(existing.Id, existing.Slug, existing.Name, 0);
        }

        await repository.AddTagAsync(entity, ct);
        await repository.SaveChangesAsync(ct);
        return new ContentTagDto(entity.Id, entity.Slug, entity.Name, 0);
    }
}
