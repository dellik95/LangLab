using LangLab.Ai.Domain.Constants;
using Microsoft.Extensions.Configuration;

namespace LangLab.Ai.Infrastructure.Options;

/// <summary>Capabilities selected when the chat and translation clients were registered.</summary>
public sealed record AiProviderRegistration(bool ChatConfigured, bool MockSelected, bool AiTranslationEnabled)
{
    internal const string AllowTestProviderKey = "Translation:AllowTestProvider";
    internal const string AzureTranslationKey = "Translation:Azure:Key";
    internal const string GoogleProjectKey = "Translation:Google:Project";

    internal bool IsTranslationConfigured(string name, IConfiguration config) => name switch
    {
        TranslationProviderNames.Azure => !string.IsNullOrWhiteSpace(config[AzureTranslationKey]),
        TranslationProviderNames.Google => !string.IsNullOrWhiteSpace(config[GoogleProjectKey]),
        TranslationProviderNames.Ai => AiTranslationEnabled,
        _ => false
    };
}
