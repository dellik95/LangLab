using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Content.Application.Features.Curriculum.Taxonomy;

public sealed class AssignCourseCategoryCommandHandler(
    ITaxonomyRepository repository,
    IClock clock)
{
    public async Task<Outcome<bool>> HandleAsync(AssignCourseCategoryRequest request, CancellationToken ct = default)
    {
        if (request.CategoryId.HasValue)
        {
            var cat = await repository.FindCategoryByIdAsync(request.CategoryId.Value, ct);
            if (cat is null)
            {
                return (DomainFailure)new NotFoundFailure("Taxonomy.CategoryNotFound", "Category not found.");
            }
        }

        await repository.SetCourseCategoryAsync(request.CourseId, request.CategoryId, clock.UtcNow, ct);
        await repository.SaveChangesAsync(ct);
        return true;
    }
}
