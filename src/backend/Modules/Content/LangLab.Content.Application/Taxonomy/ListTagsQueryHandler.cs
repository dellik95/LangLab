
namespace LangLab.Content.Application.Taxonomy;

public sealed class ListTagsQueryHandler(ITaxonomyRepository repository)
{
    public Task<IReadOnlyList<ContentTagDto>> HandleAsync(CancellationToken ct = default) =>
        repository.ListTagsAsync(ct);
}
