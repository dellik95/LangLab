namespace LangLab.Identity.Application.Features.Security.ExternalLogins;

internal static class ExternalLoginValidator
{
    private static readonly HashSet<string> SupportedProviders = new(StringComparer.OrdinalIgnoreCase)
    {
        "google",
        "microsoft",
        "apple"
    };

    internal static bool SupportsProvider(string provider) => SupportedProviders.Contains(provider);

    internal static bool HasClaims(string? subject, string? email) =>
        !string.IsNullOrWhiteSpace(subject) && !string.IsNullOrWhiteSpace(email);
}
