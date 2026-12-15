using LangLab.Ai.Application.Translation;
using LangLab.Ai.Domain.Constants;

namespace LangLab.Ai.Infrastructure.Translation;

public sealed class TranslationEndpoints : ITranslationEndpointPolicy
{
    // Exact EU service origins prevent credential forwarding to arbitrary hosts.
    private static readonly Dictionary<string, string> Origins = new()
    {
        [TranslationProviderNames.Azure] = "https://api-eur.cognitive.microsofttranslator.com",
        [TranslationProviderNames.Google] = "https://translate-eu.googleapis.com"
    };

    public bool IsAllowed(string provider, string? endpoint) => Matches(provider, endpoint);

    private static bool Matches(string provider, string? endpoint) => endpoint == "" ||
        Origins.TryGetValue(provider, out var origin) && origin == endpoint;

    public static string Resolve(string provider, string endpoint) => Matches(provider, endpoint) && Origins.TryGetValue(provider, out var origin)
        ? origin : throw new InvalidOperationException("Unsupported translation endpoint.");
}
