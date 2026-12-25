
namespace LangLab.Content.Application.Features.Curriculum.AdminCourses;

public sealed class SearchAdminCoursesQueryHandler(IAdminContentRepository repository)
{
    public Task<PagedCoursesResponse> HandleAsync(AdminCoursesQuery query, CancellationToken cancellationToken = default)
    {
        var sanitized = new AdminCoursesQuery(
            string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            string.IsNullOrWhiteSpace(query.TargetLanguage) ? null : query.TargetLanguage.Trim().ToLowerInvariant(),
            string.IsNullOrWhiteSpace(query.LevelCode) ? null : query.LevelCode.Trim().ToUpperInvariant(),
            query.Status,
            Math.Max(ContentPaginationDefaults.DefaultPage, query.Page),
            Math.Clamp(query.PageSize, 1, ContentPaginationDefaults.MaxPageSize),
            string.IsNullOrWhiteSpace(query.Program) ? null : query.Program.Trim());

        return repository.SearchCoursesAsync(sanitized, cancellationToken);
    }
}
