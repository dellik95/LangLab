using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Features.Security.Mfa;

public interface IMfaRepository
{
    Task<User?> FindUserAsync(Guid userId, CancellationToken ct);
    Task<MfaCredential?> FindMfaCredentialAsync(Guid userId, CancellationToken ct);
    Task AddMfaCredentialAsync(MfaCredential credential, CancellationToken ct);
    Task<IReadOnlyList<MfaRecoveryCode>> ListRecoveryCodesAsync(Guid userId, CancellationToken ct);
    Task ReplaceRecoveryCodesAsync(Guid userId, IReadOnlyList<MfaRecoveryCode> newCodes, CancellationToken ct);
    Task AddLoginChallengeAsync(MfaLoginChallenge challenge, CancellationToken ct);
    Task<MfaLoginChallenge?> FindLoginChallengeByHashAsync(string tokenHash, CancellationToken ct);
    Task AddAuditEntryAsync(AuditEntry entry, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
