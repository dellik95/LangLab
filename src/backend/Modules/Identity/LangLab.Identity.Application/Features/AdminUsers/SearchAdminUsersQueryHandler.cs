using LangLab.Identity.Application.Common.Constants;

namespace LangLab.Identity.Application.Features.AdminUsers;

public sealed class SearchAdminUsersQueryHandler(IAdminUserRepository repository)
{
    public Task<PagedUsersResponse> HandleAsync(AdminUsersQuery query, CancellationToken cancellationToken = default)
    {
        var sanitized = new AdminUsersQuery(
            string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            query.Status,
            Math.Max(IdentityApplicationConstants.MinPageNumber, query.Page),
            Math.Clamp(query.PageSize, 1, IdentityApplicationConstants.MaxPageSize));

        return repository.SearchUsersAsync(sanitized, cancellationToken);
    }
}
