using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Features.Curriculum.AdminCourses;

namespace LangLab.Content.Application.Features.Curriculum.Catalog;

public sealed class SearchCatalogCoursesQueryHandler(
    IPublicCatalogRepository repository,
    IUserSessionAccessor? userSession = null)
{
    public Task<PagedPublicCatalogResponse> HandleAsync(
        CatalogCoursesQuery query,
        CancellationToken cancellationToken = default)
    {
        var effectiveLocale = !string.IsNullOrWhiteSpace(query.Locale)
            ? query.Locale.Trim().ToLowerInvariant()
            : userSession?.Current.UiLocale;

        var sanitized = new CatalogCoursesQuery(
            string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            string.IsNullOrWhiteSpace(query.TargetLanguage) ? null : query.TargetLanguage.Trim().ToLowerInvariant(),
            string.IsNullOrWhiteSpace(query.InstructionLocale) ? null : query.InstructionLocale.Trim().ToLowerInvariant(),
            string.IsNullOrWhiteSpace(query.LevelCode) ? null : query.LevelCode.Trim().ToUpperInvariant(),
            Math.Max(ContentPaginationDefaults.DefaultPage, query.Page),
            Math.Clamp(query.PageSize, 1, ContentPaginationDefaults.MaxPageSize),
            string.IsNullOrWhiteSpace(query.Program) ? null : query.Program.Trim(),
            effectiveLocale);

        return repository.SearchPublishedAsync(sanitized, cancellationToken);
    }
}
