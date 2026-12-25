namespace LangLab.Identity.Application.Features.Security;

public sealed class GoogleOidcOptions
{
    public const string SectionName = "Oidc:Google";
    public string? ClientId { get; init; }
    public string? ClientSecret { get; init; }
    public string? RedirectUri { get; init; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}
