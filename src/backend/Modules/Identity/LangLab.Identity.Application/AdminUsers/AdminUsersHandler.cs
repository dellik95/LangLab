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

public interface IAdminUserRepository
{
    Task<PagedUsersResponse> SearchUsersAsync(AdminUsersQuery query, CancellationToken cancellationToken = default);
    Task<User?> FindUserWithRolesAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<int> CountActiveAdministratorsAsync(CancellationToken cancellationToken = default);
    Task RevokeAllActiveSessionsAsync(Guid userId, DateTimeOffset nowUtc, CancellationToken cancellationToken = default);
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
}
