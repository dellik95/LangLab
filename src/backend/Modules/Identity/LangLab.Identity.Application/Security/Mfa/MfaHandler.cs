using System.Security.Cryptography;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Sessions;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Security.Mfa;

public sealed class MfaHandler(
    IMfaRepository repository,
    ISessionRepository sessionRepository,
    IPasswordHasherService passwordHasher,
    ICryptoTokenService cryptoTokenService,
    IJwtTokenService jwtTokenService,
    IClock clock) : IMfaChallengeIssuer
{
    public async Task<string?> TryCreateChallengeIfMfaEnabledAsync(Guid userId, bool rememberMe, CancellationToken ct)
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

    public async Task<MfaStatusDto> GetMfaStatusAsync(Guid userId, CancellationToken ct = default)
    {
        var cred = await repository.FindMfaCredentialAsync(userId, ct);
        if (cred is null || !cred.IsEnabled)
        {
            return new MfaStatusDto(false, null, 0);
        }

        var codes = await repository.ListRecoveryCodesAsync(userId, ct);
        return new MfaStatusDto(true, cred.EnabledAtUtc, codes.Count(c => c.IsUnused));
    }

    public async Task<Outcome<MfaEnrollSetupDto>> BeginMfaEnrollmentAsync(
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

    public async Task<Outcome<MfaEnabledResultDto>> ConfirmMfaEnrollmentAsync(
        Guid userId,
        ConfirmMfaEnrollRequest request,
        string traceId,
        CancellationToken ct = default)
    {
        var cred = await repository.FindMfaCredentialAsync(userId, ct);
        if (cred is null)
        {
            return (DomainFailure)new NotFoundFailure("MfaCredential", userId.ToString());
        }

        var now = clock.UtcNow;
        if (!TotpHelper.VerifyCode(cred.SecretBase32, request.Code, now))
        {
            return (DomainFailure)ValidationFailure.ForField("code", "Invalid 6-digit authenticator code.");
        }

        cred.Activate(now);

        var plainCodes = new List<string>(10);
        var hashedEntities = new List<MfaRecoveryCode>(10);
        for (var i = 0; i < 10; i++)
        {
            var part1 = Convert.ToHexString(RandomNumberGenerator.GetBytes(2)).ToUpperInvariant();
            var part2 = Convert.ToHexString(RandomNumberGenerator.GetBytes(2)).ToUpperInvariant();
            var plain = $"{part1}-{part2}";
            plainCodes.Add(plain);
            hashedEntities.Add(MfaRecoveryCode.Create(userId, LangLab.BuildingBlocks.Domain.Helpers.HashingHelpers.Sha256Hex(plain)));
        }

        await repository.ReplaceRecoveryCodesAsync(userId, hashedEntities, ct);
        await repository.AddAuditEntryAsync(
            AuditEntry.Create(userId, userId, AuditAction.MfaEnabled, null, "{\"mfaEnabled\":true}", traceId, now),
            ct);
        await repository.SaveChangesAsync(ct);

        return new MfaEnabledResultDto(true, plainCodes);
    }

    public async Task<Outcome<MfaStatusDto>> DisableMfaAsync(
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

    public async Task<Outcome<AuthTokenPair>> VerifyMfaLoginAsync(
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
        var rawRefreshToken = cryptoTokenService.GenerateOpaqueToken();
        var refreshHash = cryptoTokenService.ComputeSha256Hex(rawRefreshToken);
        var refreshLifetime = challenge.RememberMe ? TimeSpan.FromDays(30) : TimeSpan.FromDays(7);
        var refreshExpires = now.Add(refreshLifetime);
        var familyId = Guid.CreateVersion7();

        var session = RefreshSession.Create(
            user.Id,
            familyId,
            refreshHash,
            refreshExpires,
            string.IsNullOrWhiteSpace(deviceInfo) ? "Web" : deviceInfo[..Math.Min(deviceInfo.Length, 200)],
            now,
            rawIp);

        await sessionRepository.AddRefreshSessionAsync(session, ct);
        await repository.SaveChangesAsync(ct);

        var accessToken = jwtTokenService.IssueAccessToken(user, roles, familyId);
        var dto = LoginHandler.BuildUserDto(user, roles);

        return new AuthTokenPair(accessToken.Token, accessToken.ExpiresAtUtc, rawRefreshToken, refreshExpires, dto);
    }

    // --- External OIDC Logins ---
}
