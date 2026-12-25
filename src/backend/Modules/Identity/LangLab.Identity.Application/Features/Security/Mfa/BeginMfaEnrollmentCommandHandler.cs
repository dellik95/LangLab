using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Features.Security.Mfa;

public sealed class BeginMfaEnrollmentCommandHandler(
    IMfaRepository repository,
    IPasswordHasherService passwordHasher,
    IClock clock)
{
    public async Task<Outcome<MfaEnrollSetupDto>> HandleAsync(
        Guid userId,
        BeginMfaEnrollRequest request,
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

        var secret = TotpHelper.GenerateSecretBase32();
        var now = clock.UtcNow;
        var existing = await repository.FindMfaCredentialAsync(userId, ct);
        if (existing is { IsEnabled: true })
        {
            return (DomainFailure)new ConflictFailure(
                "MFA_ALREADY_ENABLED",
                "Two-factor authentication is already enabled. Disable it before re-enrolling.");
        }

        if (existing is null)
        {
            await repository.AddMfaCredentialAsync(MfaCredential.CreatePending(userId, secret, now), ct);
        }
        else
        {
            existing.RotatePendingSecret(secret, now);
        }

        await repository.SaveChangesAsync(ct);
        var uri = TotpHelper.BuildOtpAuthUri("LangLab", user.Email, secret);
        return new MfaEnrollSetupDto(secret, uri, "LangLab", user.Email);
    }
}
