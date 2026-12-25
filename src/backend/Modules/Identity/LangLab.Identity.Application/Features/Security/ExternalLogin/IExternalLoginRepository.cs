using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Features.Security.ExternalLogins;

public interface IExternalLoginRepository
{
    Task<User?> FindUserByNormalizedEmailAsync(string normalizedEmail, CancellationToken ct);
    Task AddVerifiedExternalUserAsync(User user, Guid studentRoleId, CancellationToken ct);
    Task<IReadOnlyList<ExternalLogin>> ListExternalLoginsAsync(Guid userId, CancellationToken ct);
    Task<ExternalLogin?> FindExternalLoginByIssuerSubjectAsync(string issuer, string subject, CancellationToken ct);
    Task<ExternalLogin?> FindExternalLoginByIdAsync(Guid id, CancellationToken ct);
    Task AddExternalLoginAsync(ExternalLogin login, CancellationToken ct);
    void RemoveExternalLogin(ExternalLogin login);
    Task AddOidcStateAsync(OidcAuthState state, CancellationToken ct);
    Task<OidcAuthState?> FindOidcStateAsync(string state, CancellationToken ct);
    Task<bool> IsFeatureFlagEnabledAsync(string key, CancellationToken ct);
    Task AddAuditEntryAsync(AuditEntry entry, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
