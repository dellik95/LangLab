namespace LangLab.Speech.Application.Features.Synthesis;

public sealed class SpeechOptions
{
    public const string SectionName = "Speech";
    public const int MaxInputLength = 400;
    public const string DefaultPiperSpanishVoice = "es_ES-davefx-medium";
    public const string SecondaryPiperSpanishVoice = "es_ES-sharvard-medium";
    public const string DefaultAzureSpanishVoice = "es-ES-ElviraNeural";
    public const string SecondaryAzureSpanishVoice = "es-ES-AlvaroNeural";

    public SpeechProviderKind Provider { get; set; } = SpeechProviderKind.Disabled;
    public int TimeoutSeconds { get; set; } = 20;
    public string? PublicBlobBaseUrl { get; set; }
    public string? BlobConnectionString { get; set; }
    public string? StorageAccountName { get; set; }
    public string? Endpoint { get; set; }
    public string? ApiKey { get; set; }
    public string? AzureRegion { get; set; }
    public string? AzureKey { get; set; }
    public string DefaultSpanishVoice { get; set; } = DefaultPiperSpanishVoice;

    public bool IsConfigured => Provider switch
    {
        SpeechProviderKind.OpenAiCompatible => TryGetEndpoint(out _),
        SpeechProviderKind.AzureSpeech => !string.IsNullOrWhiteSpace(AzureRegion) && !string.IsNullOrWhiteSpace(AzureKey),
        _ => false
    };

    public bool TryGetEndpoint([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Uri? uri) =>
        Uri.TryCreate(Endpoint, UriKind.Absolute, out uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrWhiteSpace(uri.Host) && uri.Port > 0;
}
