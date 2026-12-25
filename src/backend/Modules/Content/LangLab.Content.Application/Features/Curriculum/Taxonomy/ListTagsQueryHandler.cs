
namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class ListTagsQueryHandler(ITaxonomyRepository repository)
{
    public Task<IReadOnlyList<ContentTagDto>> HandleAsync(CancellationToken ct = default) =>
        repository.ListTagsAsync(ct);
}
