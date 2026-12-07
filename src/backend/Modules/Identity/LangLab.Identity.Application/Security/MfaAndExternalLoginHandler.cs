using System.Security.Cryptography;
using System.Text;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Sessions;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Security;

public sealed record MfaStatusDto(
    bool IsEnabled,
    DateTimeOffset? EnabledAtUtc,
    int RemainingRecoveryCodes);

public sealed record BeginMfaEnrollRequest(string CurrentPassword);

public sealed record MfaEnrollSetupDto(
    string SecretBase32,
    string OtpAuthUri,
    string Issuer,
    string AccountEmail);

public sealed record ConfirmMfaEnrollRequest(string Code);

public sealed record MfaEnabledResultDto(
    bool IsEnabled,
    IReadOnlyList<string> RecoveryCodes);

public sealed record DisableMfaRequest(string CurrentPassword);

public sealed record VerifyMfaLoginRequest(
    string ChallengeToken,
    string Code);

public sealed record ExternalLoginDto(
    Guid Id,
    string Provider,
    string Email,
    DateTimeOffset LinkedAtUtc);

public sealed record OidcStartResponse(
    string Provider,
    string State,
    string Nonce,
    string AuthorizationUrl,
    DateTimeOffset ExpiresAtUtc);

public sealed record OidcCallbackRequest(
    string State,
    string Nonce,
    string Subject,
    string Email);

public interface IMfaChallengeIssuer
{
    Task<string?> TryCreateChallengeIfMfaEnabledAsync(Guid userId, bool rememberMe, CancellationToken ct);
}

public interface IMfaSecurityRepository
{
    Task<User?> FindUserAsync(Guid userId, CancellationToken ct);
    Task<User?> FindUserByNormalizedEmailAsync(string normalizedEmail, CancellationToken ct);
    Task AddVerifiedExternalUserAsync(User user, Guid studentRoleId, CancellationToken ct);
    Task<MfaCredential?> FindMfaCredentialAsync(Guid userId, CancellationToken ct);
    Task AddMfaCredentialAsync(MfaCredential credential, CancellationToken ct);
    Task<IReadOnlyList<MfaRecoveryCode>> ListRecoveryCodesAsync(Guid userId, CancellationToken ct);
    Task ReplaceRecoveryCodesAsync(Guid userId, IReadOnlyList<MfaRecoveryCode> newCodes, CancellationToken ct);
    Task AddLoginChallengeAsync(MfaLoginChallenge challenge, CancellationToken ct);
    Task<MfaLoginChallenge?> FindLoginChallengeByHashAsync(string tokenHash, CancellationToken ct);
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

public sealed class MfaAndExternalLoginHandler(
    IMfaSecurityRepository repository,
    ISessionRepository sessionRepository,
    IPasswordHasherService passwordHasher,
    ICryptoTokenService cryptoTokenService,
    IJwtTokenService jwtTokenService,
    IClock clock) : IMfaChallengeIssuer
{
    private static readonly HashSet<string> SupportedProviders = new(StringComparer.OrdinalIgnoreCase)
    {
        "google",
        "microsoft",
        "apple"
    };

    public async Task<string?> TryCreateChallengeIfMfaEnabledAsync(Guid userId, bool rememberMe, CancellationToken ct)
    {
        var cred = await repository.FindMfaCredentialAsync(userId, ct);
        if (cred is null || !cred.IsEnabled)
        {
            return null;
        }

        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        var challenge = MfaLoginChallenge.Create(userId, HashSha256(rawToken), rememberMe, clock.UtcNow, TimeSpan.FromMinutes(10));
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
            hashedEntities.Add(MfaRecoveryCode.Create(userId, HashSha256(plain)));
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
        if (string.IsNullOrWhiteSpace(request.ChallengeToken) || string.IsNullOrWhiteSpace(request.Code))
        {
            return (DomainFailure)ValidationFailure.ForField("code", "Challenge token and verification code are required.");
        }

        var now = clock.UtcNow;
        var challenge = await repository.FindLoginChallengeByHashAsync(HashSha256(request.ChallengeToken.Trim()), ct);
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
            var candidateHash = HashSha256(codeTrimmed);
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

    public async Task<OidcProvidersResponseDto> GetProvidersStatusAsync(bool googleConfigured, CancellationToken ct = default)
    {
        var googleFlag = await repository.IsFeatureFlagEnabledAsync("oidc.google.enabled", ct);
        var msFlag = await repository.IsFeatureFlagEnabledAsync("oidc.microsoft.enabled", ct);
        var appleFlag = await repository.IsFeatureFlagEnabledAsync("oidc.apple.enabled", ct);

        return new OidcProvidersResponseDto(
            new OidcProviderAvailabilityDto("google", googleFlag, googleConfigured, googleFlag && googleConfigured),
            new OidcProviderAvailabilityDto("microsoft", msFlag, false, false),
            new OidcProviderAvailabilityDto("apple", appleFlag, false, false));
    }

    public Task<OidcAuthState?> FindOidcStateAsync(string state, CancellationToken ct = default) =>
        repository.FindOidcStateAsync(state, ct);

    public async Task<Outcome<AuthTokenPair>> CompleteExternalLoginAsync(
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
        var mfaToken = await TryCreateChallengeIfMfaEnabledAsync(user.Id, rememberMe: true, ct);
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

    public async Task<IReadOnlyList<ExternalLoginDto>> ListExternalLoginsAsync(Guid userId, CancellationToken ct = default)
    {
        var list = await repository.ListExternalLoginsAsync(userId, ct);
        return list.Select(x => new ExternalLoginDto(x.Id, x.Issuer, x.Email, x.LinkedAtUtc)).ToList();
    }

    public async Task<Outcome<OidcStartResponse>> StartExternalOidcAsync(
        string provider,
        Guid? initiatingUserId,
        CancellationToken ct = default)
    {
        var normalized = (provider ?? string.Empty).Trim().ToLowerInvariant();
        if (!SupportedProviders.Contains(normalized))
        {
            return (DomainFailure)ValidationFailure.ForField("provider", $"Unsupported OIDC provider '{provider}'.");
        }

        if (normalized == "apple" && !await repository.IsFeatureFlagEnabledAsync("oidc.apple.enabled", ct))
        {
            return (DomainFailure)new ForbiddenFailure("PROVIDER_DISABLED", "Sign in with Apple is disabled by feature flag.");
        }

        var now = clock.UtcNow;
        var state = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var entity = OidcAuthState.Create(state, nonce, normalized, initiatingUserId.HasValue ? "link" : "login", initiatingUserId, now, TimeSpan.FromMinutes(10));
        await repository.AddOidcStateAsync(entity, ct);
        await repository.SaveChangesAsync(ct);

        var authUrl = $"/auth/oidc/{normalized}/callback?state={state}&nonce={nonce}";
        return new OidcStartResponse(normalized, state, nonce, authUrl, entity.ExpiresAtUtc);
    }

    public async Task<Outcome<ExternalLoginDto>> CompleteExternalLinkCallbackAsync(
        string provider,
        Guid actingUserId,
        OidcCallbackRequest request,
        string traceId,
        CancellationToken ct = default)
    {
        var normalized = (provider ?? string.Empty).Trim().ToLowerInvariant();
        var now = clock.UtcNow;
        var storedState = await repository.FindOidcStateAsync(request.State?.Trim() ?? string.Empty, ct);
        if (storedState is null
            || !storedState.IsValidAt(now)
            || !string.Equals(storedState.Provider, normalized, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(storedState.Nonce, request.Nonce?.Trim(), StringComparison.Ordinal)
            || (storedState.InitiatingUserId.HasValue && storedState.InitiatingUserId.Value != actingUserId))
        {
            return (DomainFailure)ValidationFailure.ForField("state", "OIDC state or nonce validation failed. No account was linked.");
        }

        if (string.IsNullOrWhiteSpace(request.Subject) || string.IsNullOrWhiteSpace(request.Email))
        {
            return (DomainFailure)ValidationFailure.ForField("subject", "OIDC subject and email claims are required.");
        }

        var existingBinding = await repository.FindExternalLoginByIssuerSubjectAsync(normalized, request.Subject.Trim(), ct);
        if (existingBinding is not null)
        {
            return (DomainFailure)new ConflictFailure("EXTERNAL_LOGIN_DUPLICATE", "This external account is already linked to a user.");
        }

        storedState.Consume(now);
        var link = ExternalLogin.Create(actingUserId, normalized, request.Subject, request.Email, now);
        await repository.AddExternalLoginAsync(link, ct);
        await repository.AddAuditEntryAsync(
            AuditEntry.Create(actingUserId, actingUserId, AuditAction.ExternalLoginLinked, null, $"{{\"provider\":\"{normalized}\",\"email\":\"{link.Email}\"}}", traceId, now),
            ct);
        await repository.SaveChangesAsync(ct);

        return new ExternalLoginDto(link.Id, link.Issuer, link.Email, link.LinkedAtUtc);
    }

    public async Task<Outcome<bool>> UnlinkExternalLoginAsync(
        Guid userId,
        Guid externalLoginId,
        string traceId,
        CancellationToken ct = default)
    {
        var link = await repository.FindExternalLoginByIdAsync(externalLoginId, ct);
        if (link is null || link.UserId != userId)
        {
            return (DomainFailure)new NotFoundFailure("ExternalLogin", externalLoginId.ToString());
        }

        repository.RemoveExternalLogin(link);
        await repository.AddAuditEntryAsync(
            AuditEntry.Create(userId, userId, AuditAction.ExternalLoginUnlinked, $"{{\"provider\":\"{link.Issuer}\"}}", null, traceId, clock.UtcNow),
            ct);
        await repository.SaveChangesAsync(ct);
        return true;
    }

    public static string HashSha256(string input) =>
        LangLab.BuildingBlocks.Domain.Helpers.HashingHelpers.Sha256Hex(input);
}
