using System.Security.Cryptography;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Features.Security.Mfa;

public sealed class TryCreateChallengeIfMfaEnabledCommandHandler(
    IMfaRepository repository,
    IClock clock) : IMfaChallengeIssuer
{
    public async Task<string?> HandleAsync(Guid userId, bool rememberMe, CancellationToken ct)
    {
        var cred = await repository.FindMfaCredentialAsync(userId, ct);
        if (cred is null || !cred.IsEnabled)
        {
            return null;
        }

        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        var challenge = MfaLoginChallenge.Create(userId, LangLab.BuildingBlocks.Domain.Helpers.HashingHelpers.Sha256Hex(rawToken), rememberMe, clock.UtcNow, TimeSpan.FromMinutes(10));
        await repository.AddLoginChallengeAsync(challenge, ct);
        await repository.SaveChangesAsync(ct);
        return rawToken;
    }

    Task<string?> IMfaChallengeIssuer.TryCreateChallengeIfMfaEnabledAsync(Guid userId, bool rememberMe, CancellationToken ct) =>
        HandleAsync(userId, rememberMe, ct);
}
