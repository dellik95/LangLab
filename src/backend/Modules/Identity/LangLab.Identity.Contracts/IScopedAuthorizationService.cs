namespace LangLab.Identity.Contracts;

public sealed record ScopedRoleAssignmentDto(
    Guid Id,
    string RoleCode,
    string RoleName,
    string ScopeType,
    string? ScopeId,
    DateTimeOffset GrantedAtUtc);

/// <summary>
/// Hierarchical scoped authorization checker (#118 [ACL]):
/// Global ⊃ Language(code) ⊃ Course(id). Global Administrator always passes.
/// </summary>
public interface IScopedAuthorizationService
{
    Task<bool> HasScopedRoleAsync(
        Guid userId,
        IReadOnlyCollection<string> allowedRoles,
        string? languageCode = null,
        Guid? courseId = null,
        CancellationToken cancellationToken = default);
}
