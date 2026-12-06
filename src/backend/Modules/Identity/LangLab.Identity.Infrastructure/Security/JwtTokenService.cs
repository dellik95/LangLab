using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.Constants;
using LangLab.Identity.Application.Sessions;
using LangLab.Identity.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public const string CredentialsVersionClaim = "cred_ver";
    public const string SessionFamilyClaim = "sid";
    public const string ScopedRoleClaim = "role_scope";
    public const string RefreshCookieName = "langlab_refresh_token";
    public const string DefaultDevSigningKey = "LangLab_Local_Development_Signing_Key_Must_Be_At_Least_32_Bytes_Long!";

    public string Issuer { get; init; } = "https://api.langlab.local";
    public string Audience { get; init; } = "langlab-web";
    public string SigningKey { get; init; } = DefaultDevSigningKey;
    public int AccessTokenMinutes { get; init; } = IdentityApplicationConstants.AccessTokenDefaultMinutes;
    public int RefreshTokenDays { get; init; } = IdentityApplicationConstants.RefreshTokenDefaultDays;
}

public sealed class JwtTokenService(IOptions<JwtOptions> options, IClock clock) : IJwtTokenService
{
    public IssuedAccessToken IssueAccessToken(User user, IReadOnlyList<string> roles, Guid? sessionFamilyId = null)
    {
        var cfg = options.Value;
        var nowUtc = clock.UtcNow;
        var expiresAtUtc = nowUtc.AddMinutes(cfg.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.Profile?.DisplayName ?? user.Email),
            new(JwtOptions.CredentialsVersionClaim, user.CredentialsVersion.ToString())
        };

        if (sessionFamilyId.HasValue)
        {
            claims.Add(new Claim(JwtOptions.SessionFamilyClaim, sessionFamilyId.Value.ToString()));
        }

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        foreach (var ra in user.RoleAssignments.Where(r => r.Role is not null))
        {
            var scopeValue = $"{ra.Role!.Code}:{ra.ScopeType}:{ra.ScopeId ?? "*"}";
            claims.Add(new Claim(JwtOptions.ScopedRoleClaim, scopeValue));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: cfg.Issuer,
            audience: cfg.Audience,
            claims: claims,
            notBefore: nowUtc.UtcDateTime,
            expires: expiresAtUtc.UtcDateTime,
            signingCredentials: credentials);

        var serialized = new JwtSecurityTokenHandler().WriteToken(token);
        return new IssuedAccessToken(serialized, expiresAtUtc);
    }
}
