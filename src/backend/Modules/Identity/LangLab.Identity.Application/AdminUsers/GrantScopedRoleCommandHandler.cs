using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.AdminUsers;

public sealed class GrantScopedRoleCommandHandler(
    IAdminUserRepository repository,
    IClock clock,
    IEntitlementChecker? entitlementChecker = null)
{
    public async Task<Outcome<ScopedRoleAssignmentDto>> HandleAsync(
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
        if (entitlementChecker is not null) await entitlementChecker.InvalidateCacheAsync(user.Id);

        return new ScopedRoleAssignmentDto(
            created.Id,
            role.Code,
            role.Name,
            created.ScopeType.ToString(),
            created.ScopeId,
            nowUtc);
    }
}
