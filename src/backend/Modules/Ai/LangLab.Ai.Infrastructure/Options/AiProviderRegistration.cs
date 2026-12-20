using LangLab.Ai.Domain.Constants;

namespace LangLab.Ai.Infrastructure.Options;

public sealed record AiProviderRegistration(bool ChatConfigured, bool MockSelected)
{
    internal bool IsTranslationConfigured(string name, TranslationOptions options) => name switch
    {
        TranslationProviderNames.Azure => !string.IsNullOrWhiteSpace(options.Azure.Key),
        TranslationProviderNames.Google => !string.IsNullOrWhiteSpace(options.Google.Project),
        TranslationProviderNames.Ai => ChatConfigured,
        _ => false
    };
}
