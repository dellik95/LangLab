using LangLab.Content.Domain.Taxonomy;

namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class RemoveTagAssignmentCommandHandler(ITaxonomyRepository repository)
{
    public async Task<IReadOnlyList<ContentTagDto>> HandleAsync(AssignTagRequest request, CancellationToken ct = default)
    {
        var normalizedType = ContentTagLink.NormalizeEntityType(request.EntityType);
        await repository.RemoveTagLinkAsync(normalizedType, request.EntityId, request.TagId, ct);
        await repository.SaveChangesAsync(ct);
        return await repository.GetEntityTagsAsync(normalizedType, request.EntityId, ct);
    }
}
