using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Features.Sessions;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Security.Mfa;

public sealed class VerifyMfaLoginCommandHandler(
    IMfaRepository repository,
    ISessionRepository sessionRepository,
    ICryptoTokenService cryptoTokenService,
    IJwtTokenService jwtTokenService,
    IClock clock)
{
    public async Task<Outcome<AuthTokenPair>> HandleAsync(
        VerifyMfaLoginRequest request,
        string deviceInfo,
        string? rawIp,
        CancellationToken ct = default)
    {
        if (!MfaLoginValidator.HasChallengeAndCode(request))
        {
            return (DomainFailure)ValidationFailure.ForField("code", "Challenge token and verification code are required.");
        }

        var now = clock.UtcNow;
        var challenge = await repository.FindLoginChallengeByHashAsync(LangLab.BuildingBlocks.Domain.Helpers.HashingHelpers.Sha256Hex(request.ChallengeToken.Trim()), ct);
        if (challenge is null || !challenge.IsValidAt(now))
        {
            return (DomainFailure)new UnauthorizedFailure("MFA_CHALLENGE_INVALID", "MFA challenge expired or invalid. Please sign in again.");
        }

        var cred = await repository.FindMfaCredentialAsync(challenge.UserId, ct);
        if (cred is null || !cred.IsEnabled)
        {
            return (DomainFailure)new UnauthorizedFailure("MFA_NOT_ENABLED", "MFA is not enabled on this account.");
        }

        var codeTrimmed = request.Code.Trim().ToUpperInvariant();
        var isTotpValid = TotpHelper.VerifyCode(cred.SecretBase32, codeTrimmed, now);
        if (!isTotpValid)
        {
            var codes = await repository.ListRecoveryCodesAsync(challenge.UserId, ct);
            var candidateHash = LangLab.BuildingBlocks.Domain.Helpers.HashingHelpers.Sha256Hex(codeTrimmed);
            var matchingRecovery = codes.FirstOrDefault(c => c.IsUnused && c.CodeHash == candidateHash);
            if (matchingRecovery is null)
            {
                return (DomainFailure)new UnauthorizedFailure("MFA_INVALID_CODE", "Invalid authenticator or recovery code.");
            }

            matchingRecovery.MarkUsed(now);
        }

        challenge.Consume(now);

        var user = await sessionRepository.FindUserWithAuthDataByIdAsync(challenge.UserId, ct);
        if (user is null || user.Status != UserStatus.Active)
        {
            return (DomainFailure)new UnauthorizedFailure("INVALID_USER", "Account is not active.");
        }

        var roles = LoginHandler.ExtractRoles(user);
        return await SessionIssuance.IssueAsync(user, roles, cryptoTokenService, jwtTokenService,
            sessionRepository, repository.SaveChangesAsync, now, challenge.RememberMe ? SessionIssuance.RememberedChallengeDays : SessionIssuance.StandardChallengeDays,
            SessionIssuance.ChallengeDevice(deviceInfo, "Web"), rawIp, ct);
    }
}
