using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Security.Mfa;

public sealed class DisableMfaCommandHandler(
    IMfaRepository repository,
    IPasswordHasherService passwordHasher,
    IClock clock)
{
    public async Task<Outcome<MfaStatusDto>> HandleAsync(
        Guid userId,
        DisableMfaRequest request,
        string traceId,
        CancellationToken ct = default)
    {
        var user = await repository.FindUserAsync(userId, ct);
        if (user is null)
        {
            return (DomainFailure)new NotFoundFailure("User", userId.ToString());
        }

        if (string.IsNullOrWhiteSpace(request.CurrentPassword) ||
            !passwordHasher.VerifyPassword(user.PasswordHash, request.CurrentPassword))
        {
            return (DomainFailure)new UnauthorizedFailure("REAUTH_REQUIRED", "Current password verification failed.");
        }

        var cred = await repository.FindMfaCredentialAsync(userId, ct);
        var now = clock.UtcNow;
        if (cred is not null)
        {
            cred.Disable(now);
            await repository.ReplaceRecoveryCodesAsync(userId, [], ct);
            await repository.AddAuditEntryAsync(
                AuditEntry.Create(userId, userId, AuditAction.MfaDisabled, "{\"mfaEnabled\":true}", "{\"mfaEnabled\":false}", traceId, now),
                ct);
            await repository.SaveChangesAsync(ct);
        }

        return new MfaStatusDto(false, null, 0);
    }
}
