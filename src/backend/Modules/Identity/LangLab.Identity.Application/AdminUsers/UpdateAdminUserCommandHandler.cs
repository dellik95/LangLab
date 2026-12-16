using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.AdminUsers;

public sealed class UpdateAdminUserCommandHandler(
    IAdminUserRepository repository,
    IClock clock,
    IEntitlementChecker? entitlementChecker = null)
{
    private const int MaxPlanReasonLength = 400;
    private const string DefaultPlanReason = "Administrative plan assignment";

    public async Task<Outcome<AdminUserSummaryDto>> HandleAsync(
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

            if (request.PlanUntilUtc <= nowUtc || request.PlanReason?.Length > MaxPlanReasonLength ||
                (request.PlanUntilUtc is not null && string.IsNullOrWhiteSpace(request.PlanReason)))
                return (DomainFailure)ValidationFailure.ForField("planUntilUtc", "Temporary access requires a future deadline and a reason.");

            var prior = JsonSerializer.Serialize(new { user.ManualPlanCode, user.ManualPlanUntilUtc });
            user.SetManualPlan(request.PlanCode, request.PlanUntilUtc);
            var grant = JsonSerializer.Serialize(new
            {
                user.ManualPlanCode, user.ManualPlanUntilUtc,
                Reason = request.PlanReason?.Trim() ?? DefaultPlanReason
            });
            await repository.AddAuditEntryAsync(
                AuditEntry.Create(actorId, user.Id, AuditAction.UserPlanChanged, prior, grant, traceId, nowUtc),
                cancellationToken);
        }

        if (auditAction.HasValue)
        {
            var newSnapshot = JsonSerializer.Serialize(new { role = targetRole, status = user.Status.ToString(), planCode = user.EffectivePlan(nowUtc) });
            await repository.AddAuditEntryAsync(
                AuditEntry.Create(actorId, user.Id, auditAction.Value, oldSnapshot, newSnapshot, traceId, nowUtc),
                cancellationToken);
        }

        await repository.SaveChangesAsync(cancellationToken);
        if (entitlementChecker is not null) await entitlementChecker.InvalidateCacheAsync(user.Id);

        return new AdminUserSummaryDto(
            user.Id,
            user.Email,
            user.Profile?.DisplayName ?? user.Email,
            targetRole,
            user.Status,
            user.Profile?.ActiveTargetLanguage ?? DefaultLocales.Spanish,
            user.CredentialsVersion,
            user.CreatedAtUtc,
            user.EffectivePlan(nowUtc));
    }
}
