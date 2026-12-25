using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using LangLab.Identity.Application.Features.Security;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace LangLab.Identity.Infrastructure.Security;

public sealed class GoogleOidcClient(
    IHttpClientFactory httpClientFactory,
    IOptions<GoogleOidcOptions> options,
    IMemoryCache cache) : IGoogleOidcClient
{
    private const string GoogleAuthEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string GoogleTokenEndpoint = "https://oauth2.googleapis.com/token";
    private const string GoogleJwksEndpoint = "https://www.googleapis.com/oauth2/v3/certs";
    private const string JwksCacheKey = "google:oidc:jwks:v1";

    private readonly GoogleOidcOptions _opts = options.Value;

    public bool IsConfigured => _opts.IsConfigured;

    public string BuildAuthorizationUrl(string state, string nonce, string redirectUri)
    {
        var effectiveRedirect = string.IsNullOrWhiteSpace(_opts.RedirectUri) ? redirectUri : _opts.RedirectUri!;
        var query = new Dictionary<string, string>
        {
            ["client_id"] = _opts.ClientId ?? string.Empty,
            ["redirect_uri"] = effectiveRedirect,
            ["response_type"] = "code",
            ["scope"] = "openid email profile",
            ["state"] = state,
            ["nonce"] = nonce,
            ["prompt"] = "select_account"
        };

        var qs = string.Join("&", query.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
        return $"{GoogleAuthEndpoint}?{qs}";
    }

    public async Task<VerifiedExternalIdentity?> ExchangeCodeAndValidateAsync(
        string code,
        string expectedNonce,
        string redirectUri,
        CancellationToken ct = default)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var effectiveRedirect = string.IsNullOrWhiteSpace(_opts.RedirectUri) ? redirectUri : _opts.RedirectUri!;
        using var client = httpClientFactory.CreateClient("GoogleOidc");

        using var tokenRes = await client.PostAsync(
            GoogleTokenEndpoint,
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["code"] = code,
                ["client_id"] = _opts.ClientId!,
                ["client_secret"] = _opts.ClientSecret!,
                ["redirect_uri"] = effectiveRedirect,
                ["grant_type"] = "authorization_code"
            }),
            ct);

        if (!tokenRes.IsSuccessStatusCode)
        {
            return null;
        }

        var tokenBody = await tokenRes.Content.ReadAsStringAsync(ct);
        using var tokenDoc = JsonDocument.Parse(tokenBody);
        if (!tokenDoc.RootElement.TryGetProperty("id_token", out var idTokenEl))
        {
            return null;
        }

        var idToken = idTokenEl.GetString();
        if (string.IsNullOrWhiteSpace(idToken))
        {
            return null;
        }

        var keys = await GetGoogleSigningKeysAsync(client, ct);
        if (keys.Count == 0)
        {
            return null;
        }

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var validationParams = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuers = ["https://accounts.google.com", "accounts.google.com"],
            ValidateAudience = true,
            ValidAudience = _opts.ClientId,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = keys,
            ClockSkew = TimeSpan.FromMinutes(2)
        };

        try
        {
            var principal = handler.ValidateToken(idToken, validationParams, out _);
            var nonce = principal.FindFirstValue("nonce");
            if (!string.Equals(nonce, expectedNonce, StringComparison.Ordinal))
            {
                return null;
            }

            var sub = principal.FindFirstValue("sub");
            var email = principal.FindFirstValue("email");
            var name = principal.FindFirstValue("name") ?? email ?? "Google User";
            var emailVerifiedStr = principal.FindFirstValue("email_verified");
            var emailVerified = string.Equals(emailVerifiedStr, "true", StringComparison.OrdinalIgnoreCase);

            if (string.IsNullOrWhiteSpace(sub) || string.IsNullOrWhiteSpace(email))
            {
                return null;
            }

            return new VerifiedExternalIdentity("google", sub, email.Trim().ToLowerInvariant(), name.Trim(), emailVerified);
        }
        catch (SecurityTokenException)
        {
            return null;
        }
    }

    private async Task<IReadOnlyCollection<SecurityKey>> GetGoogleSigningKeysAsync(HttpClient client, CancellationToken ct)
    {
        if (cache.TryGetValue<IReadOnlyCollection<SecurityKey>>(JwksCacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        using var res = await client.GetAsync(GoogleJwksEndpoint, ct);
        if (!res.IsSuccessStatusCode)
        {
            return [];
        }

        var json = await res.Content.ReadAsStringAsync(ct);
        var jwks = new JsonWebKeySet(json);
        var keys = jwks.GetSigningKeys().ToArray();
        cache.Set(JwksCacheKey, (IReadOnlyCollection<SecurityKey>)keys, TimeSpan.FromHours(1));
        return keys;
    }
}
