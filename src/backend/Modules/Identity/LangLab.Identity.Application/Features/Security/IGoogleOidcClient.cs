namespace LangLab.Identity.Application.Features.Security;

public interface IGoogleOidcClient
{
    bool IsConfigured { get; }
    string BuildAuthorizationUrl(string state, string nonce, string redirectUri);
    Task<VerifiedExternalIdentity?> ExchangeCodeAndValidateAsync(
        string code,
        string expectedNonce,
        string redirectUri,
        CancellationToken ct = default);
}
