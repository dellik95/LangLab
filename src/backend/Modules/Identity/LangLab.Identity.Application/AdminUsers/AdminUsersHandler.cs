using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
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

public sealed class AdminUsersHandler(
    IAdminUserRepository repository,
    IClock clock,
    IEntitlementChecker? entitlementChecker = null)
{
    public Task<PagedUsersResponse> SearchAsync(AdminUsersQuery query, CancellationToken cancellationToken = default)
    {
        var sanitized = new AdminUsersQuery(
            string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            query.Status,
            Math.Max(IdentityApplicationConstants.MinPageNumber, query.Page),
            Math.Clamp(query.PageSize, 1, IdentityApplicationConstants.MaxPageSize));

        return repository.SearchUsersAsync(sanitized, cancellationToken);
    }

    public async Task<Outcome<AdminUserSummaryDto>> UpdateAsync(
        Guid targetUserId,
        UpdateAdminUserRequest request,
        Guid actorId,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.FindUserWithRolesAsync(targetUserId, cancellationToken);
        if (user is null)
        {
            return (DomainFailure)new NotFoundFailure(IdentityErrorCodes.UserNotFound, "User not found.");
        }

        if (user.CredentialsVersion != request.ExpectedCredentialsVersion)
        {
            return (DomainFailure)new ConflictFailure(
                ErrorCodes.Conflict,
                "User record was modified by another administrator. Reload and retry.");
        }

        var currentRole = user.RoleAssignments
            .Select(ra => ra.Role?.Code)
            .FirstOrDefault(code => string.Equals(code, IdentityRoles.Administrator, StringComparison.OrdinalIgnoreCase))
            ?? IdentityRoles.Student;

        var isCurrentlyActiveAdmin =
            user.Status == UserStatus.Active &&
            string.Equals(currentRole, IdentityRoles.Administrator, StringComparison.OrdinalIgnoreCase);

        var targetRole = string.IsNullOrWhiteSpace(request.Role) ? currentRole : request.Role.Trim();
        if (!string.Equals(targetRole, IdentityRoles.Student, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(targetRole, IdentityRoles.Administrator, StringComparison.OrdinalIgnoreCase))
        {
            return (DomainFailure)ValidationFailure.ForField("role", "Unsupported role value.");
        }

        var targetStatus = request.Status ?? user.Status;
        var willNoLongerBeActiveAdmin = isCurrentlyActiveAdmin &&
            (targetStatus != UserStatus.Active ||
             !string.Equals(targetRole, IdentityRoles.Administrator, StringComparison.OrdinalIgnoreCase));

        if (willNoLongerBeActiveAdmin)
        {
            var activeAdminCount = await repository.CountActiveAdministratorsAsync(cancellationToken);
            if (activeAdminCount <= 1)
            {
                return (DomainFailure)new ConflictFailure(
                    IdentityErrorCodes.LastAdminCannotBeRemoved,
                    "Cannot block or demote the last active administrator.");
            }
        }

        var nowUtc = clock.UtcNow;
        var oldSnapshot = JsonSerializer.Serialize(new { role = currentRole, status = user.Status.ToString() });
        AuditAction? auditAction = null;

        if (!string.Equals(targetRole, currentRole, StringComparison.OrdinalIgnoreCase))
        {
            var newRoleId = string.Equals(targetRole, IdentityRoles.Administrator, StringComparison.OrdinalIgnoreCase)
                ? IdentityRoleIds.Administrator
                : IdentityRoleIds.Student;
            user.ReplaceGlobalRoles(newRoleId);
            auditAction = AuditAction.UserRoleChanged;
        }

        if (targetStatus == UserStatus.Blocked && user.Status != UserStatus.Blocked)
        {
            user.Block();
            await repository.RevokeAllActiveSessionsAsync(user.Id, nowUtc, cancellationToken);
            auditAction = AuditAction.UserBlocked;
        }
        else if (targetStatus == UserStatus.Active && user.Status == UserStatus.Blocked)
        {
            user.Unblock();
            auditAction = AuditAction.UserUnblocked;
        }

        if (!string.IsNullOrWhiteSpace(request.PlanCode))
        {
            if (!PlanCodes.IsValid(request.PlanCode))
            {
                return (DomainFailure)ValidationFailure.ForField("planCode", "Unsupported plan code. Allowed: free, premium, team.");
            }

            user.ChangePlan(request.PlanCode);
        }

        if (auditAction.HasValue)
        {
            var newSnapshot = JsonSerializer.Serialize(new { role = targetRole, status = user.Status.ToString(), planCode = user.PlanCode });
            await repository.AddAuditEntryAsync(
                AuditEntry.Create(actorId, user.Id, auditAction.Value, oldSnapshot, newSnapshot, traceId, nowUtc),
                cancellationToken);
        }

        await repository.SaveChangesAsync(cancellationToken);
        entitlementChecker?.InvalidateCache(user.Id);

        return new AdminUserSummaryDto(
            user.Id,
            user.Email,
            user.Profile?.DisplayName ?? user.Email,
            targetRole,
            user.Status,
            user.Profile?.ActiveTargetLanguage ?? DefaultLocales.Spanish,
            user.CredentialsVersion,
            user.CreatedAtUtc,
            user.PlanCode);
    }

    public async Task<Outcome<AdminUserDetailDto>> GetDetailAsync(
        Guid targetUserId,
        Guid actorId,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.FindUserFullDetailAsync(targetUserId, cancellationToken);
        if (user is null)
        {
            return (DomainFailure)new NotFoundFailure(IdentityErrorCodes.UserNotFound, "User not found.");
        }

        var nowUtc = clock.UtcNow;

        // GDPR accountability: log every staff view of a user's PII detail card (#46 [O03])
        await repository.AddAuditEntryAsync(
            AuditEntry.Create(
                actorId,
                user.Id,
                AuditAction.UserPiiViewed,
                oldValueJson: null,
                newValueJson: JsonSerializer.Serialize(new { viewedBy = actorId, viewedAtUtc = nowUtc }),
                traceId,
                nowUtc),
            cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        var recentLogs = await repository.SearchAuditLogsAsync(
            action: null,
            targetUserId: user.Id,
            page: 1,
            pageSize: 20,
            cancellationToken);

        var scopedRoles = user.RoleAssignments
            .Where(ra => ra.Role is not null)
            .OrderBy(ra => ra.Role!.Code)
            .Select(ra => new ScopedRoleAssignmentDto(
                ra.Id,
                ra.Role!.Code,
                ra.Role.Name,
                ra.ScopeType.ToString(),
                ra.ScopeId,
                ra.CreatedAtUtc))
            .ToArray();

        var langProfiles = user.LanguageProfiles
            .OrderBy(lp => lp.TargetLanguage.Value)
            .Select(lp => new AdminUserLanguageProfileDto(
                lp.TargetLanguage.Value,
                lp.LevelScale,
                lp.LevelCode,
                lp.OnboardingStep.ToString(),
                lp.DailyMinutes,
                lp.CompletedAtUtc))
            .ToArray();

        var activeSessions = user.RefreshSessions
            .Where(s => !s.IsRevoked && !s.IsExpired(nowUtc))
            .OrderByDescending(s => s.LastActiveAtUtc)
            .Select(s => new AdminUserSessionItemDto(
                s.Id,
                string.IsNullOrWhiteSpace(s.DeviceSummary) ? RefreshSession.SummarizeDevice(s.DeviceInfo) : s.DeviceSummary,
                s.MaskedIp,
                s.CreatedAtUtc,
                s.LastActiveAtUtc == default ? s.CreatedAtUtc : s.LastActiveAtUtc,
                s.ExpiresAtUtc,
                s.IsRevoked))
            .ToArray();

        return new AdminUserDetailDto(
            user.Id,
            user.Email,
            user.Profile?.DisplayName ?? user.Email,
            user.Status,
            user.PlanCode,
            user.Profile?.UiLocale ?? DefaultLocales.Ukrainian,
            user.Profile?.ActiveTargetLanguage ?? DefaultLocales.Spanish,
            user.Profile?.Timezone ?? "UTC",
            user.CredentialsVersion,
            user.CreatedAtUtc,
            user.EmailConfirmedAtUtc,
            scopedRoles,
            langProfiles,
            activeSessions,
            recentLogs.Items);
    }

    public async Task<Outcome<int>> RevokeUserSessionsAsync(
        Guid targetUserId,
        Guid actorId,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.FindUserWithRolesAsync(targetUserId, cancellationToken);
        if (user is null)
        {
            return (DomainFailure)new NotFoundFailure(IdentityErrorCodes.UserNotFound, "User not found.");
        }

        var nowUtc = clock.UtcNow;
        var count = await repository.RevokeAllActiveSessionsAsync(user.Id, nowUtc, cancellationToken);
        user.BumpCredentialsVersion();

        await repository.AddAuditEntryAsync(
            AuditEntry.Create(
                actorId,
                user.Id,
                AuditAction.UserSessionsRevoked,
                oldValueJson: null,
                newValueJson: JsonSerializer.Serialize(new { revokedSessions = count }),
                traceId,
                nowUtc),
            cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return count;
    }

    public Task<PagedAuditLogsResponse> SearchAuditLogsAsync(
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

    public async Task<AdminRolesOverviewDto> GetRolesOverviewAsync(
        string? roleCode = null,
        CancellationToken cancellationToken = default)
    {
        var roles = await repository.GetAllRolesAsync(cancellationToken);
        var assignments = await repository.GetAllRoleAssignmentsAsync(roleCode, cancellationToken);
        return new AdminRolesOverviewDto(
            roles.OrderBy(r => r.Code).Select(r => new RoleDefinitionDto(r.Id, r.Code, r.Name)).ToArray(),
            assignments);
    }

    public async Task<Outcome<ScopedRoleAssignmentDto>> GrantScopedRoleAsync(
        Guid targetUserId,
        GrantScopedRoleRequest request,
        Guid actorId,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.FindUserWithRolesAsync(targetUserId, cancellationToken);
        if (user is null)
        {
            return (DomainFailure)new NotFoundFailure(IdentityErrorCodes.UserNotFound, "User not found.");
        }

        var allRoles = await repository.GetAllRolesAsync(cancellationToken);
        var role = allRoles.FirstOrDefault(r => string.Equals(r.Code, request.RoleCode?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (role is null)
        {
            return (DomainFailure)ValidationFailure.ForField("roleCode", $"Unknown role '{request.RoleCode}'.");
        }

        if (request.ScopeType != RoleScopeType.Global && string.IsNullOrWhiteSpace(request.ScopeId))
        {
            return (DomainFailure)ValidationFailure.ForField("scopeId", "ScopeId is required for Language or Course scoped roles.");
        }

        var created = user.GrantScopedRole(role.Id, request.ScopeType, request.ScopeId);
        if (created is null)
        {
            return (DomainFailure)new ConflictFailure(ErrorCodes.Conflict, "User already has this exact scoped role assignment.");
        }

        await repository.AddRoleAssignmentAsync(created, cancellationToken);
        var nowUtc = clock.UtcNow;
        await repository.AddAuditEntryAsync(
            AuditEntry.Create(
                actorId,
                user.Id,
                AuditAction.ScopedRoleGranted,
                oldValueJson: null,
                newValueJson: JsonSerializer.Serialize(new { role = role.Code, scopeType = created.ScopeType.ToString(), scopeId = created.ScopeId }),
                traceId,
                nowUtc),
            cancellationToken);

        await repository.SaveChangesAsync(cancellationToken);
        entitlementChecker?.InvalidateCache(user.Id);

        return new ScopedRoleAssignmentDto(
            created.Id,
            role.Code,
            role.Name,
            created.ScopeType.ToString(),
            created.ScopeId,
            nowUtc);
    }

    public async Task<CommandOutcome> RevokeScopedRoleAsync(
        Guid targetUserId,
        Guid assignmentId,
        Guid actorId,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var user = await repository.FindUserWithRolesAsync(targetUserId, cancellationToken);
        if (user is null)
        {
            return (DomainFailure)new NotFoundFailure(IdentityErrorCodes.UserNotFound, "User not found.");
        }

        var existing = user.RoleAssignments.FirstOrDefault(ra => ra.Id == assignmentId);
        if (existing is null)
        {
            return (DomainFailure)new NotFoundFailure(ErrorCodes.NotFound, "Role assignment not found.");
        }

        var isRemovingGlobalAdmin =
            existing.RoleId == IdentityRoleIds.Administrator &&
            existing.ScopeType == RoleScopeType.Global &&
            user.Status == UserStatus.Active;

        if (isRemovingGlobalAdmin)
        {
            var activeAdmins = await repository.CountActiveAdministratorsAsync(cancellationToken);
            if (activeAdmins <= 1)
            {
                return (DomainFailure)new ConflictFailure(
                    IdentityErrorCodes.LastAdminCannotBeRemoved,
                    "Cannot revoke the global Administrator role from the last active administrator.");
            }
        }

        user.RevokeRoleAssignment(assignmentId);
        repository.RemoveRoleAssignment(existing);
        var nowUtc = clock.UtcNow;
        await repository.AddAuditEntryAsync(
            AuditEntry.Create(
                actorId,
                user.Id,
                AuditAction.ScopedRoleRevoked,
                oldValueJson: JsonSerializer.Serialize(new { role = existing.Role?.Code, scopeType = existing.ScopeType.ToString(), scopeId = existing.ScopeId }),
                newValueJson: null,
                traceId,
                nowUtc),
            cancellationToken);

        await repository.SaveChangesAsync(cancellationToken);
        entitlementChecker?.InvalidateCache(user.Id);
        return Success.Value;
    }
}
