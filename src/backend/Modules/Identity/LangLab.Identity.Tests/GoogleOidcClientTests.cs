using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.Identity.Application.Features.Security;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace LangLab.Identity.Tests;

public sealed class GoogleOidcClientTests
{
    [Fact]
    public void BuildAuthorizationUrl_ContainsStandardOidcParametersAndClientId()
    {
        var client = new GoogleOidcClient(
            new StubHttpClientFactory(_ => new HttpResponseMessage(HttpStatusCode.OK)),
            Options.Create(new GoogleOidcOptions
            {
                ClientId = "123456.apps.googleusercontent.com",
                ClientSecret = "GOCSPX-test-secret"
            }),
            new MemoryCache(new MemoryCacheOptions()));

        Assert.True(client.IsConfigured);

        var url = client.BuildAuthorizationUrl("state-abc", "nonce-xyz", "http://localhost:5080/api/auth/oidc/google/callback");
        Assert.StartsWith("https://accounts.google.com/o/oauth2/v2/auth?", url);
        Assert.Contains("client_id=123456.apps.googleusercontent.com", url);
        Assert.Contains("response_type=code", url);
        Assert.Contains("scope=openid%20email%20profile", url);
        Assert.Contains("state=state-abc", url);
        Assert.Contains("nonce=nonce-xyz", url);
        Assert.Contains("redirect_uri=http%3A%2F%2Flocalhost%3A5080%2Fapi%2Fauth%2Foidc%2Fgoogle%2Fcallback", url);
    }

    [Fact]
    public async Task ExchangeCodeAndValidateAsync_ValidatesRs256IdTokenAndRejectsNonceMismatch()
    {
        using var rsa = RSA.Create(2048);
        var rsaKey = new RsaSecurityKey(rsa) { KeyId = "google-test-kid-1" };
        var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(rsaKey);
        jwk.Kid = rsaKey.KeyId;
        jwk.Use = "sig";
        jwk.Alg = SecurityAlgorithms.RsaSha256;

        var jwksJson = JsonSerializer.Serialize(new { keys = new[] { new { kty = jwk.Kty, kid = jwk.Kid, use = jwk.Use, alg = jwk.Alg, n = jwk.N, e = jwk.E } } });

        const string clientId = "987654.apps.googleusercontent.com";
        var idToken = CreateSignedIdToken(rsaKey, clientId, "google-sub-42", "Learner@Example.com", "Maria Garcia", "expected-nonce-1", emailVerified: true);
        var tokenResponseJson = JsonSerializer.Serialize(new { id_token = idToken, access_token = "ya29.fake" });

        var httpFactory = new StubHttpClientFactory(req =>
        {
            if (req.RequestUri!.AbsoluteUri.Contains("oauth2.googleapis.com/token"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(tokenResponseJson, Encoding.UTF8, "application/json")
                };
            }

            if (req.RequestUri.AbsoluteUri.Contains("googleapis.com/oauth2/v3/certs"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(jwksJson, Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var client = new GoogleOidcClient(
            httpFactory,
            Options.Create(new GoogleOidcOptions { ClientId = clientId, ClientSecret = "GOCSPX-secret" }),
            new MemoryCache(new MemoryCacheOptions()));

        // Valid code + matching nonce succeeds
        var verified = await client.ExchangeCodeAndValidateAsync("auth-code-1", "expected-nonce-1", "http://localhost:5080/api/auth/oidc/google/callback");
        Assert.NotNull(verified);
        Assert.Equal("google", verified!.Issuer);
        Assert.Equal("google-sub-42", verified.Subject);
        Assert.Equal("learner@example.com", verified.Email);
        Assert.Equal("Maria Garcia", verified.DisplayName);
        Assert.True(verified.EmailVerified);

        // Nonce mismatch is rejected (CSRF / replay defense)
        var rejected = await client.ExchangeCodeAndValidateAsync("auth-code-1", "wrong-nonce", "http://localhost:5080/api/auth/oidc/google/callback");
        Assert.Null(rejected);
    }

    private static string CreateSignedIdToken(
        RsaSecurityKey key,
        string audience,
        string sub,
        string email,
        string name,
        string nonce,
        bool emailVerified)
    {
        var handler = new JwtSecurityTokenHandler();
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = "https://accounts.google.com",
            Audience = audience,
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", sub),
                new Claim("email", email),
                new Claim("name", name),
                new Claim("nonce", nonce),
                new Claim("email_verified", emailVerified ? "true" : "false")
            ]),
            NotBefore = DateTime.UtcNow.AddMinutes(-1),
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256)
        };
        return handler.WriteToken(handler.CreateToken(descriptor));
    }

    private sealed class StubHttpClientFactory(Func<HttpRequestMessage, HttpResponseMessage> responder) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new StubHandler(responder), disposeHandler: false);

        private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                Task.FromResult(responder(request));
        }
    }
}
