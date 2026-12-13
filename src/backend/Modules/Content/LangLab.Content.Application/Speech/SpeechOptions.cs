using LangLab.BuildingBlocks.Domain.Helpers;
using LangLab.Content.Contracts;
using Microsoft.Extensions.Options;

namespace LangLab.Content.Application.Speech;

public sealed class SpeechOptions
{
    public const string SectionName = "Speech";
    public const int MaxInputLength = 400;
    public const string DefaultPiperSpanishVoice = "es_ES-davefx-medium";
    public const string SecondaryPiperSpanishVoice = "es_ES-sharvard-medium";
    public const string DefaultAzureSpanishVoice = "es-ES-ElviraNeural";
    public const string SecondaryAzureSpanishVoice = "es-ES-AlvaroNeural";

    public SpeechProviderKind Provider { get; set; } = SpeechProviderKind.Disabled;
    public string? Endpoint { get; set; }
    public string? ApiKey { get; set; }
    public string? AzureRegion { get; set; }
    public string? AzureKey { get; set; }
    public string DefaultSpanishVoice { get; set; } = DefaultPiperSpanishVoice;
}
