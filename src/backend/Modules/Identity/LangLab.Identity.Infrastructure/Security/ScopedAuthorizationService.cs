using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class ScopedAuthorizationService(IdentityDbContext dbContext) : IScopedAuthorizationService
{
    public async Task<bool> HasScopedRoleAsync(
        Guid userId,
        IReadOnlyCollection<string> allowedRoles,
        string? languageCode = null,
        Guid? courseId = null,
        CancellationToken cancellationToken = default)
    {
        var assignments = await dbContext.RoleAssignments
            .AsNoTracking()
            .Include(ra => ra.Role)
            .Where(ra => ra.UserId == userId && ra.Role != null)
            .Select(ra => new { RoleCode = ra.Role!.Code, ra.ScopeType, ra.ScopeId })
            .ToListAsync(cancellationToken);

        // Global Administrator has unrestricted access across every scope (#118)
        if (assignments.Any(a =>
            string.Equals(a.RoleCode, IdentityRoles.Administrator, StringComparison.OrdinalIgnoreCase) &&
            a.ScopeType == RoleScopeType.Global))
        {
            return true;
        }

        var roleSet = new HashSet<string>(allowedRoles, StringComparer.OrdinalIgnoreCase);
        var normalizedLang = string.IsNullOrWhiteSpace(languageCode) ? null : languageCode.Trim().ToLowerInvariant();
        var courseIdStr = courseId?.ToString();

        foreach (var a in assignments)
        {
            if (!roleSet.Contains(a.RoleCode))
            {
                continue;
            }

            // Hierarchy: Global ⊃ Language(code) ⊃ Course(id)
            if (a.ScopeType == RoleScopeType.Global)
            {
                return true;
            }

            if (a.ScopeType == RoleScopeType.Language &&
                !string.IsNullOrWhiteSpace(normalizedLang) &&
                string.Equals(a.ScopeId, normalizedLang, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (a.ScopeType == RoleScopeType.Course &&
                !string.IsNullOrWhiteSpace(courseIdStr) &&
                string.Equals(a.ScopeId, courseIdStr, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
