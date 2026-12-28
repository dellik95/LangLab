using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.AdminUsers;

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
    string? PlanCode = null,
    DateTimeOffset? PlanUntilUtc = null,
    string? PlanReason = null);
public sealed record AdminUserLanguageProfileDto(
    string TargetLanguage,
    string LevelScale,
    string? LevelCode,
    string OnboardingStep,
    int DailyGoalPoints,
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
    string Name)
{
    public bool IsStaff => IdentityRoles.AllStaffRoles.Contains(Code);
    public bool Edit => IdentityRoles.ContentEditors.Contains(Code);
    public bool Review => IdentityRoles.ContentReviewers.Contains(Code);
    public bool Publish => IdentityRoles.ContentPublishers.Contains(Code);
    public bool Support => IdentityRoles.SupportReaders.Contains(Code);
    public bool Admin => Code == IdentityRoles.Administrator;
}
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
    IReadOnlyList<AdminRoleAssignmentOverviewDto> Assignments)
{
    public IReadOnlyList<string> ScopeTypes { get; } = Enum.GetNames<RoleScopeType>();
}
public sealed record GrantScopedRoleRequest(
    string RoleCode,
    RoleScopeType ScopeType = RoleScopeType.Global,
    string? ScopeId = null);
