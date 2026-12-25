using LangLab.Identity.Application.Features.Security.ExternalLogins;
using LangLab.Identity.Application.Features.Security.Mfa;
using LangLab.Identity.Application.Features.Security;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Repositories;

public sealed class MfaSecurityRepository(IdentityDbContext db) : IMfaRepository, IExternalLoginRepository
{
    public Task<User?> FindUserAsync(Guid userId, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);

    public Task<User?> FindUserByNormalizedEmailAsync(string normalizedEmail, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, ct);

    public async Task AddVerifiedExternalUserAsync(User user, Guid studentRoleId, CancellationToken ct)
    {
        await db.Users.AddAsync(user, ct);
        await db.RoleAssignments.AddAsync(RoleAssignment.Create(user.Id, studentRoleId, Domain.Enums.RoleScopeType.Global, null), ct);
    }

    public Task<MfaCredential?> FindMfaCredentialAsync(Guid userId, CancellationToken ct) =>
        db.MfaCredentials.FirstOrDefaultAsync(m => m.UserId == userId, ct);

    public Task AddMfaCredentialAsync(MfaCredential credential, CancellationToken ct) =>
        db.MfaCredentials.AddAsync(credential, ct).AsTask();

    public async Task<IReadOnlyList<MfaRecoveryCode>> ListRecoveryCodesAsync(Guid userId, CancellationToken ct) =>
        await db.MfaRecoveryCodes.Where(c => c.UserId == userId).ToListAsync(ct);

    public async Task ReplaceRecoveryCodesAsync(Guid userId, IReadOnlyList<MfaRecoveryCode> newCodes, CancellationToken ct)
    {
        var oldCodes = await db.MfaRecoveryCodes.Where(c => c.UserId == userId).ToListAsync(ct);
        if (oldCodes.Count > 0)
        {
            db.MfaRecoveryCodes.RemoveRange(oldCodes);
        }

        if (newCodes.Count > 0)
        {
            await db.MfaRecoveryCodes.AddRangeAsync(newCodes, ct);
        }
    }

    public Task AddLoginChallengeAsync(MfaLoginChallenge challenge, CancellationToken ct) =>
        db.MfaLoginChallenges.AddAsync(challenge, ct).AsTask();

    public Task<MfaLoginChallenge?> FindLoginChallengeByHashAsync(string tokenHash, CancellationToken ct) =>
        db.MfaLoginChallenges.FirstOrDefaultAsync(c => c.ChallengeTokenHash == tokenHash, ct);

    public async Task<IReadOnlyList<ExternalLogin>> ListExternalLoginsAsync(Guid userId, CancellationToken ct) =>
        await db.ExternalLogins.AsNoTracking().Where(e => e.UserId == userId).OrderBy(e => e.LinkedAtUtc).ToListAsync(ct);

    public Task<ExternalLogin?> FindExternalLoginByIssuerSubjectAsync(string issuer, string subject, CancellationToken ct) =>
        db.ExternalLogins.FirstOrDefaultAsync(e => e.Issuer == issuer && e.Subject == subject, ct);

    public Task<ExternalLogin?> FindExternalLoginByIdAsync(Guid id, CancellationToken ct) =>
        db.ExternalLogins.FirstOrDefaultAsync(e => e.Id == id, ct);

    public Task AddExternalLoginAsync(ExternalLogin login, CancellationToken ct) =>
        db.ExternalLogins.AddAsync(login, ct).AsTask();

    public void RemoveExternalLogin(ExternalLogin login) => db.ExternalLogins.Remove(login);

    public Task AddOidcStateAsync(OidcAuthState state, CancellationToken ct) =>
        db.OidcAuthStates.AddAsync(state, ct).AsTask();

    public Task<OidcAuthState?> FindOidcStateAsync(string state, CancellationToken ct) =>
        db.OidcAuthStates.FirstOrDefaultAsync(s => s.State == state, ct);

    public async Task<bool> IsFeatureFlagEnabledAsync(string key, CancellationToken ct)
    {
        var flag = await db.FeatureFlags.AsNoTracking().FirstOrDefaultAsync(f => f.Key == key, ct);
        return flag?.Enabled ?? false;
    }

    public Task AddAuditEntryAsync(AuditEntry entry, CancellationToken ct) =>
        db.AuditEntries.AddAsync(entry, ct).AsTask();

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
