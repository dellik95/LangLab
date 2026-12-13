namespace LangLab.Ai.Domain.Entities;

public static class TranslationEndpoints
{
    // Exact EU service origins prevent credential forwarding to arbitrary hosts.
    private static readonly Dictionary<string, string> Origins = new()
    {
        ["Azure"] = "https://api-eur.cognitive.microsofttranslator.com",
        ["Google"] = "https://translate-eu.googleapis.com"
    };

    public static bool IsAllowed(string provider, string? endpoint) => endpoint == "" ||
        Origins.TryGetValue(provider, out var origin) && origin == endpoint;

    public static string Resolve(string provider, string endpoint) => IsAllowed(provider, endpoint)
        ? Origins[provider] : throw new InvalidOperationException("Unsupported translation endpoint.");
}
