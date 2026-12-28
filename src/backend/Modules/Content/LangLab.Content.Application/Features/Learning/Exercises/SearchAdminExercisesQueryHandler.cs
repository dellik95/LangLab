using static LangLab.Content.Application.Features.Learning.Exercises.AdminExercisesRules;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class SearchAdminExercisesQueryHandler(IExerciseRepository repository)
{
    public async Task<PagedAdminExercisesResponse> HandleAsync(
        AdminExerciseSearchQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var normalized = query with { Page = page, PageSize = pageSize };

        var (items, totalCount) = await repository.SearchAdminAsync(normalized, cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));

        return new PagedAdminExercisesResponse(
            items.Select(MapAdminDto).ToArray(),
            page,
            pageSize,
            totalCount,
            totalPages);
    }
}
