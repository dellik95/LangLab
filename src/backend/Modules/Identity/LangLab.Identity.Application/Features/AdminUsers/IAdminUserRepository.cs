using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.AdminUsers;

public interface IAdminUserRepository
{
    Task<PagedUsersResponse> SearchUsersAsync(AdminUsersQuery query, CancellationToken cancellationToken = default);
    Task<User?> FindUserWithRolesAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<User?> FindUserFullDetailAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<int> CountActiveAdministratorsAsync(CancellationToken cancellationToken = default);
    Task<int> RevokeAllActiveSessionsAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Role>> GetAllRolesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AdminRoleAssignmentOverviewDto>> GetAllRoleAssignmentsAsync(string? roleCode = null, CancellationToken cancellationToken = default);
    Task<PagedAuditLogsResponse> SearchAuditLogsAsync(string? action, Guid? targetUserId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task AddRoleAssignmentAsync(RoleAssignment assignment, CancellationToken cancellationToken = default);
    void RemoveRoleAssignment(RoleAssignment assignment);
    Task AddAuditEntryAsync(AuditEntry entry, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
