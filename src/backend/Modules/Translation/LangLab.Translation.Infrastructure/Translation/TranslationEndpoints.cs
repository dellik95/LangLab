using LangLab.Translation.Application.Features.Translation;
using LangLab.BuildingBlocks.Domain.Compliance;
using LangLab.Translation.Infrastructure.Options;
using LangLab.Translation.Domain.Constants;

namespace LangLab.Translation.Infrastructure.Translation;

public sealed class TranslationEndpoints : ITranslationEndpointPolicy
{
    // Exact EU service origins prevent credential forwarding to arbitrary hosts.
    private static readonly Dictionary<string, string> Origins = new()
    {
        [TranslationProviderNames.Azure] = "https://api-eur.cognitive.microsofttranslator.com",
        [TranslationProviderNames.Google] = "https://translate-eu.googleapis.com"
    };

    public bool IsAllowed(string provider, string? endpoint, string? region = null) =>
        Matches(provider, endpoint) && RegionAllowed(provider, region);

    internal static bool RegionAllowed(string provider, string? region) =>
        string.IsNullOrEmpty(region) || provider switch
        {
            TranslationProviderNames.Google => region == GoogleTranslationOptions.EuLocation,
            TranslationProviderNames.Azure => EuDataResidencyValidator.IsApprovedEuRegion(region) &&
                !region.Equals("norwayeast", StringComparison.OrdinalIgnoreCase) &&
                !region.Equals("switzerlandnorth", StringComparison.OrdinalIgnoreCase),
            _ => false
        };

    internal static bool Matches(string provider, string? endpoint) => endpoint == "" ||
        Origins.TryGetValue(provider, out var origin) && origin == endpoint;

    public static string Resolve(string provider, string endpoint) => Matches(provider, endpoint) && Origins.TryGetValue(provider, out var origin)
        ? origin : throw new InvalidOperationException("Unsupported translation endpoint.");
}
