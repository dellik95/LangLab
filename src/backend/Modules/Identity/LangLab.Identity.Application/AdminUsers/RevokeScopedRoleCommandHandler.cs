using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.AdminUsers;

public sealed class RevokeScopedRoleCommandHandler(
    IAdminUserRepository repository,
    IClock clock,
    IEntitlementChecker? entitlementChecker = null)
{
    public async Task<CommandOutcome> HandleAsync(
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
        if (entitlementChecker is not null) await entitlementChecker.InvalidateCacheAsync(user.Id);
        return Success.Value;
    }
}
