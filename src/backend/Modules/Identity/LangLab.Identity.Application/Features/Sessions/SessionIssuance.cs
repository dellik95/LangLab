using LangLab.Identity.Application.Common.Abstractions;
using LangLab.Identity.Application.Common.Constants;
using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Features.Sessions;

internal static class SessionIssuance
{
    internal const int RememberedPasswordDays = IdentityApplicationConstants.RefreshTokenDefaultDays * 2;
    internal const int RememberedChallengeDays = 30;
    internal const int StandardChallengeDays = 7;
    private const int ChallengeDeviceLength = 200;

    internal static string ChallengeDevice(string? device, string fallback) =>
        string.IsNullOrWhiteSpace(device) ? fallback : device[..Math.Min(device.Length, ChallengeDeviceLength)];

    internal static async Task<AuthTokenPair> IssueAsync(User user, IReadOnlyList<string> roles,
        ICryptoTokenService tokens, IJwtTokenService jwt, ISessionRepository sessions, Func<CancellationToken, Task> save,
        DateTimeOffset now, int lifetimeDays, string device, string? ip, CancellationToken ct)
    {
        var family = Guid.CreateVersion7();
        var raw = tokens.GenerateOpaqueToken();
        var expires = now.AddDays(lifetimeDays);
        var session = RefreshSession.Create(user.Id, family, tokens.ComputeSha256Hex(raw), expires, device, now, ip);
        await sessions.AddRefreshSessionAsync(session, ct);
        var access = jwt.IssueAccessToken(user, roles, family);
        await save(ct);
        return new AuthTokenPair(access.Token, access.ExpiresAtUtc, raw, expires, LoginHandler.BuildUserDto(user, roles, now));
    }
}
