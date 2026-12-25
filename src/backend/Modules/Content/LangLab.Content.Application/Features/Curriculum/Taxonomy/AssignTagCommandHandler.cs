using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Domain.Taxonomy;

namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class AssignTagCommandHandler(
    ITaxonomyRepository repository,
    IClock clock)
{
    public async Task<Outcome<IReadOnlyList<ContentTagDto>>> HandleAsync(AssignTagRequest request, CancellationToken ct = default)
    {
        var tag = await repository.FindTagByIdAsync(request.TagId, ct);
        if (tag is null)
        {
            return (DomainFailure)new NotFoundFailure("Taxonomy.TagNotFound", "Tag not found.");
        }

        var normalizedType = ContentTagLink.NormalizeEntityType(request.EntityType);
        // Idempotent deduplication (#85 [H02]: re-attaching same tag keeps exactly 1 link)
        var exists = await repository.HasTagLinkAsync(normalizedType, request.EntityId, request.TagId, ct);
        if (!exists)
        {
            await repository.AddTagLinkAsync(ContentTagLink.Create(normalizedType, request.EntityId, request.TagId, clock.UtcNow), ct);
            await repository.SaveChangesAsync(ct);
        }

        return (await repository.GetEntityTagsAsync(normalizedType, request.EntityId, ct)).ToArray();
    }
}
