namespace LangLab.Identity.Application.Security;

public sealed class GoogleOidcOptions
{
    public const string SectionName = "Oidc:Google";
    public string? ClientId { get; init; }
    public string? ClientSecret { get; init; }
    public string? RedirectUri { get; init; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}

public sealed record VerifiedExternalIdentity(
    string Issuer,
    string Subject,
    string Email,
    string DisplayName,
    bool EmailVerified);

public sealed record OidcProviderAvailabilityDto(
    string Provider,
    bool EnabledByFlag,
    bool Configured,
    bool Ready);

public sealed record OidcProvidersResponseDto(
    OidcProviderAvailabilityDto Google,
    OidcProviderAvailabilityDto Microsoft,
    OidcProviderAvailabilityDto Apple);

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
