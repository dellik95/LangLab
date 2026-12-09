using LangLab.Identity.Application.Security.Mfa;
using System.Security.Cryptography;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Sessions;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Security.ExternalLogins;

public sealed class CompleteExternalLoginCommandHandler(
    IExternalLoginRepository repository,
    ISessionRepository sessionRepository,
    IPasswordHasherService passwordHasher,
    ICryptoTokenService cryptoTokenService,
    IJwtTokenService jwtTokenService,
    IClock clock,
    IMfaChallengeIssuer challenges)
{
    public async Task<Outcome<AuthTokenPair>> HandleAsync(
        string provider,
        string state,
        VerifiedExternalIdentity identity,
        string deviceInfo,
        string? rawIp,
        string traceId,
        CancellationToken ct = default)
    {
        var normalized = (provider ?? string.Empty).Trim().ToLowerInvariant();
        var now = clock.UtcNow;

        var storedState = await repository.FindOidcStateAsync(state?.Trim() ?? string.Empty, ct);
        if (storedState is null
            || !storedState.IsValidAt(now)
            || !string.Equals(storedState.Provider, normalized, StringComparison.OrdinalIgnoreCase)
            || storedState.FlowKind != "login")
        {
            return (DomainFailure)ValidationFailure.ForField("state", "OIDC login state expired or invalid.");
        }

        if (!identity.EmailVerified)
        {
            return (DomainFailure)new ForbiddenFailure("OIDC_EMAIL_UNVERIFIED", "Your Google email must be verified to sign in.");
        }

        storedState.Consume(now);

        User? user = null;
        var existingLink = await repository.FindExternalLoginByIssuerSubjectAsync(normalized, identity.Subject, ct);
        if (existingLink is not null)
        {
            user = await sessionRepository.FindUserWithAuthDataByIdAsync(existingLink.UserId, ct);
        }
        else
        {
            var normalizedEmail = identity.Email.Trim().ToLowerInvariant();
            var existingByEmail = await repository.FindUserByNormalizedEmailAsync(normalizedEmail, ct);
            if (existingByEmail is not null)
            {
                if (existingByEmail.Status == UserStatus.Blocked || existingByEmail.Status == UserStatus.Deleted)
                {
                    return (DomainFailure)new ForbiddenFailure("ACCOUNT_UNAVAILABLE", "Account is blocked or deleted.");
                }

                if (existingByEmail.Status == UserStatus.Pending)
                {
                    existingByEmail.ConfirmEmail(now);
                }

                await repository.AddExternalLoginAsync(ExternalLogin.Create(existingByEmail.Id, normalized, identity.Subject, normalizedEmail, now), ct);
                await repository.AddAuditEntryAsync(
                    AuditEntry.Create(existingByEmail.Id, existingByEmail.Id, AuditAction.ExternalLoginLinked, null, $"{{\"provider\":\"{normalized}\",\"email\":\"{normalizedEmail}\"}}", traceId, now),
                    ct);
                await repository.SaveChangesAsync(ct);
                user = await sessionRepository.FindUserWithAuthDataByIdAsync(existingByEmail.Id, ct);
            }
            else
            {
                var randomPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                var passwordHash = passwordHasher.HashPassword(randomPassword);
                var emailVo = BuildingBlocks.Domain.ValueObjects.Email.FromTrusted(normalizedEmail);
                var createdUser = User.Register(emailVo, passwordHash, identity.DisplayName, DefaultLocales.Ukrainian, DefaultLocales.Spanish);
                createdUser.ConfirmEmail(now);

                await repository.AddVerifiedExternalUserAsync(createdUser, IdentityRoleIds.Student, ct);
                await repository.AddExternalLoginAsync(ExternalLogin.Create(createdUser.Id, normalized, identity.Subject, normalizedEmail, now), ct);
                await repository.AddAuditEntryAsync(
                    AuditEntry.Create(createdUser.Id, createdUser.Id, AuditAction.UserRegistered, null, $"{{\"provider\":\"{normalized}\",\"email\":\"{normalizedEmail}\"}}", traceId, now),
                    ct);
                await repository.SaveChangesAsync(ct);
                user = await sessionRepository.FindUserWithAuthDataByIdAsync(createdUser.Id, ct);
            }
        }

        if (user is null || user.Status != UserStatus.Active)
        {
            return (DomainFailure)new UnauthorizedFailure("INVALID_USER", "Account is not active.");
        }

        var roles = LoginHandler.ExtractRoles(user);
        if (roles.Count == 0)
        {
            roles = [IdentityRoles.Student];
        }

        // Never bypass TOTP MFA when signing in with Google!
        var mfaToken = await challenges.TryCreateChallengeIfMfaEnabledAsync(user.Id, rememberMe: true, ct);
        if (!string.IsNullOrEmpty(mfaToken))
        {
            return new AuthTokenPair(
                string.Empty,
                now,
                string.Empty,
                now,
                LoginHandler.BuildUserDto(user, roles),
                MfaRequired: true,
                MfaChallengeToken: mfaToken);
        }

        var rawRefreshToken = cryptoTokenService.GenerateOpaqueToken();
        var refreshHash = cryptoTokenService.ComputeSha256Hex(rawRefreshToken);
        var refreshExpires = now.AddDays(30);
        var familyId = Guid.CreateVersion7();

        var session = RefreshSession.Create(
            user.Id,
            familyId,
            refreshHash,
            refreshExpires,
            string.IsNullOrWhiteSpace(deviceInfo) ? "Google OIDC" : deviceInfo[..Math.Min(deviceInfo.Length, 200)],
            now,
            rawIp);

        await sessionRepository.AddRefreshSessionAsync(session, ct);
        await repository.SaveChangesAsync(ct);

        var accessToken = jwtTokenService.IssueAccessToken(user, roles, familyId);
        return new AuthTokenPair(accessToken.Token, accessToken.ExpiresAtUtc, rawRefreshToken, refreshExpires, LoginHandler.BuildUserDto(user, roles));
    }
}
