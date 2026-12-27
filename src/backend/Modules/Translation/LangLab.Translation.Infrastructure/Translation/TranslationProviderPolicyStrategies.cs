using LangLab.BuildingBlocks.Domain.Compliance;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace LangLab.Translation.Infrastructure.Translation;

public interface ITranslationProviderPolicyStrategy
{
    string ProviderName { get; }
    string AllowedOrigin { get; }
    bool IsRegionAllowed(string? region);
    void ValidateOptions(TranslationOptions options, ValidateOptionsResultBuilder errors);
    IReadOnlyList<string> GetDirections(TranslationOptions options);
}

public sealed class AzureTranslationEndpointPolicy : ITranslationProviderPolicyStrategy
{
    private const string EuOrigin = "https://api-eur.cognitive.microsofttranslator.com";

    public string ProviderName => TranslationProviderNames.Azure;
    public string AllowedOrigin => EuOrigin;

    public bool IsRegionAllowed(string? region) =>
        string.IsNullOrEmpty(region) ||
        (EuDataResidencyValidator.IsApprovedEuRegion(region)
            && !region.Equals("norwayeast", StringComparison.OrdinalIgnoreCase)
            && !region.Equals("switzerlandnorth", StringComparison.OrdinalIgnoreCase));

    public void ValidateOptions(TranslationOptions options, ValidateOptionsResultBuilder errors)
    {
        if (!IsRegionAllowed(options.Azure.Region))
        {
            errors.AddError("Translation:Azure:Region must match an allowed EU region.");
        }
    }

    public IReadOnlyList<string> GetDirections(TranslationOptions options) => options.Azure.Directions;
}

public sealed class GoogleTranslationEndpointPolicy : ITranslationProviderPolicyStrategy
{
    private const string EuOrigin = "https://translate-eu.googleapis.com";

    public string ProviderName => TranslationProviderNames.Google;
    public string AllowedOrigin => EuOrigin;

    public bool IsRegionAllowed(string? region) =>
        string.IsNullOrEmpty(region) || region == GoogleTranslationOptions.EuLocation;

    public void ValidateOptions(TranslationOptions options, ValidateOptionsResultBuilder errors)
    {
        if (!string.IsNullOrWhiteSpace(options.Google.Project)
            && options.Google.Location != GoogleTranslationOptions.EuLocation)
        {
            errors.AddError("Translation:Google:Location must match the supported EU location.");
        }
    }

    public IReadOnlyList<string> GetDirections(TranslationOptions options) => options.Google.Directions;
}
