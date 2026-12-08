using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.AdminUsers;

public sealed record AdminUsersQuery(
    string? Search = null,
    UserStatus? Status = null,
    int Page = IdentityApplicationConstants.MinPageNumber,
    int PageSize = IdentityApplicationConstants.DefaultPageSize);

public sealed record AdminUserSummaryDto(
    Guid Id,
    string Email,
    string DisplayName,
    string Role,
    UserStatus Status,
    string ActiveTargetLanguage,
    int CredentialsVersion,
    DateTimeOffset CreatedAtUtc,
    string PlanCode = PlanCodes.Free);

public sealed record PagedUsersResponse(
    IReadOnlyList<AdminUserSummaryDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record UpdateAdminUserRequest(
    string? Role,
    UserStatus? Status,
    int ExpectedCredentialsVersion,
    string? PlanCode = null);

public sealed record AdminUserLanguageProfileDto(
    string TargetLanguage,
    string LevelScale,
    string? LevelCode,
    string OnboardingStep,
    int DailyMinutes,
    DateTimeOffset? CompletedAtUtc);

public sealed record AdminUserSessionItemDto(
    Guid SessionId,
    string DeviceSummary,
    string? MaskedIp,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset LastActiveAtUtc,
    DateTimeOffset ExpiresAtUtc,
    bool IsRevoked);

public sealed record AuditLogEntryDto(
    Guid Id,
    Guid? ActorId,
    string? ActorEmail,
    Guid? TargetId,
    string Action,
    string? OldValueJson,
    string? NewValueJson,
    string TraceId,
    DateTimeOffset CreatedAtUtc);

public sealed record PagedAuditLogsResponse(
    IReadOnlyList<AuditLogEntryDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record AdminUserDetailDto(
    Guid Id,
    string Email,
    string DisplayName,
    UserStatus Status,
    string PlanCode,
    string UiLocale,
    string ActiveTargetLanguage,
    string Timezone,
    int CredentialsVersion,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? EmailConfirmedAtUtc,
    IReadOnlyList<ScopedRoleAssignmentDto> ScopedRoles,
    IReadOnlyList<AdminUserLanguageProfileDto> LanguageProfiles,
    IReadOnlyList<AdminUserSessionItemDto> ActiveSessions,
    IReadOnlyList<AuditLogEntryDto> RecentAuditLogs);

public sealed record RoleDefinitionDto(
    Guid Id,
    string Code,
    string Name);

public sealed record AdminRoleAssignmentOverviewDto(
    Guid AssignmentId,
    Guid UserId,
    string UserEmail,
    string DisplayName,
    string RoleCode,
    string RoleName,
    string ScopeType,
    string? ScopeId,
    DateTimeOffset GrantedAtUtc);

public sealed record AdminRolesOverviewDto(
    IReadOnlyList<RoleDefinitionDto> Roles,
    IReadOnlyList<AdminRoleAssignmentOverviewDto> Assignments);

public sealed record GrantScopedRoleRequest(
    string RoleCode,
    RoleScopeType ScopeType = RoleScopeType.Global,
    string? ScopeId = null);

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
