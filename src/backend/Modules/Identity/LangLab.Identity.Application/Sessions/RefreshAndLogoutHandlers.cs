using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Application.Abstractions;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Sessions;

public sealed class RefreshSessionHandler(
    ISessionRepository repository,
    ICryptoTokenService cryptoTokenService,
    IJwtTokenService jwtTokenService,
    IClock clock)
{
    public async Task<Outcome<AuthTokenPair>> HandleAsync(
        string? rawRefreshToken,
        string deviceInfo,
        CancellationToken cancellationToken = default,
        string? rawIp = null)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return (DomainFailure)new UnauthorizedFailure(
                IdentityErrorCodes.RefreshTokenInvalid,
                "Refresh session is missing.");
        }

        var nowUtc = clock.UtcNow;
        var tokenHash = cryptoTokenService.ComputeSha256Hex(rawRefreshToken.Trim());
        var existing = await repository.FindRefreshSessionByTokenHashAsync(tokenHash, cancellationToken);

        if (existing is null)
        {
            return (DomainFailure)new UnauthorizedFailure(
                IdentityErrorCodes.RefreshTokenInvalid,
                "Refresh session is invalid.");
        }

        if (existing.IsRevoked)
        {
            // Token reuse detected — revoke the entire token family immediately
            var family = await repository.FindSessionsByFamilyIdAsync(existing.FamilyId, cancellationToken);
            foreach (var member in family)
            {
                member.Revoke(nowUtc);
            }

            await repository.SaveChangesAsync(cancellationToken);

            return (DomainFailure)new UnauthorizedFailure(
                IdentityErrorCodes.RefreshTokenReused,
                "Refresh token reuse detected. Session family has been revoked.");
        }

        if (existing.IsExpired(nowUtc))
        {
            existing.Revoke(nowUtc);
            await repository.SaveChangesAsync(cancellationToken);

            return (DomainFailure)new UnauthorizedFailure(
                IdentityErrorCodes.RefreshTokenInvalid,
                "Refresh session has expired.");
        }

        var user = await repository.FindUserWithAuthDataByIdAsync(existing.UserId, cancellationToken);
        if (user is null || user.Status != UserStatus.Active)
        {
            var family = await repository.FindSessionsByFamilyIdAsync(existing.FamilyId, cancellationToken);
            foreach (var member in family)
            {
                member.Revoke(nowUtc);
            }

            await repository.SaveChangesAsync(cancellationToken);

            return (DomainFailure)new UnauthorizedFailure(
                IdentityErrorCodes.AccountBlocked,
                "Account is no longer active.");
        }

        var newRawToken = cryptoTokenService.GenerateOpaqueToken();
        var newTokenHash = cryptoTokenService.ComputeSha256Hex(newRawToken);
        var newExpiresAtUtc = nowUtc.AddDays(IdentityApplicationConstants.RefreshTokenDefaultDays);

        var replacement = RefreshSession.Create(
            user.Id,
            existing.FamilyId,
            newTokenHash,
            newExpiresAtUtc,
            string.IsNullOrWhiteSpace(deviceInfo) ? existing.DeviceInfo : deviceInfo,
            nowUtc,
            rawIp);

        existing.Revoke(nowUtc, replacement.Id);
        await repository.AddRefreshSessionAsync(replacement, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        var roles = LoginHandler.ExtractRoles(user);
        var accessToken = jwtTokenService.IssueAccessToken(user, roles, existing.FamilyId);

        return new AuthTokenPair(
            accessToken.Token,
            accessToken.ExpiresAtUtc,
            newRawToken,
            newExpiresAtUtc,
            LoginHandler.BuildUserDto(user, roles));
    }
}

public sealed class LogoutHandler(
    ISessionRepository repository,
    ICryptoTokenService cryptoTokenService,
    IClock clock)
{
    public async Task HandleAsync(string? rawRefreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return;
        }

        var tokenHash = cryptoTokenService.ComputeSha256Hex(rawRefreshToken.Trim());
        var existing = await repository.FindRefreshSessionByTokenHashAsync(tokenHash, cancellationToken);
        if (existing is null || existing.IsRevoked)
        {
            return;
        }

        existing.Revoke(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
    }
}
