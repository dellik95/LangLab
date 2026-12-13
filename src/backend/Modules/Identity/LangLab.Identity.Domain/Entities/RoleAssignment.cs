using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Domain.Entities;

public sealed class RoleAssignment : AuditableEntity<Guid>
{
    private RoleAssignment() { }

    public Guid UserId { get; private set; }
    public Guid RoleId { get; private set; }
    public RoleScopeType ScopeType { get; private set; } = RoleScopeType.Global;
    public string? ScopeId { get; private set; }

    public Role? Role { get; private set; }

    public static RoleAssignment Create(Guid userId, Guid roleId, RoleScopeType scopeType, string? scopeId) => new()
    {
        Id = Guid.CreateVersion7(),
        UserId = userId,
        RoleId = roleId,
        ScopeType = scopeType,
        ScopeId = scopeId
    };
}
