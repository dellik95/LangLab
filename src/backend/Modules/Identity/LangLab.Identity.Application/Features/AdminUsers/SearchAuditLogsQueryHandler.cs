
namespace LangLab.Identity.Application.Features.AdminUsers;

public sealed class SearchAuditLogsQueryHandler(IAdminUserRepository repository)
{
    public Task<PagedAuditLogsResponse> HandleAsync(
        string? action,
        Guid? targetUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default) =>
        repository.SearchAuditLogsAsync(
            action,
            targetUserId,
            Math.Max(1, page),
            Math.Clamp(pageSize, 1, 100),
            cancellationToken);
}
