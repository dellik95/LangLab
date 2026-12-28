
namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class ListCategoriesQueryHandler(ITaxonomyRepository repository)
{
    public Task<IReadOnlyList<ContentCategoryDto>> HandleAsync(CancellationToken ct = default) =>
        repository.ListCategoriesAsync(ct);
}
