using System.Security;
using System.Text;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Speech.Application.Features.Synthesis;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Speech.Infrastructure.Providers;

public sealed class AzureSpeechProviderStrategy(
    IHttpClientFactory httpClientFactory,
    ILogger<AzureSpeechProviderStrategy> logger) : ISpeechProviderStrategy
{
    private const string AzureOutputFormat = "audio-24khz-96kbitrate-mono-mp3";
    private const string DefaultXmlLang = "es-ES";

    public SpeechProviderKind ProviderKind => SpeechProviderKind.AzureSpeech;

    public bool IsConfigured(SpeechOptions options) =>
        !string.IsNullOrWhiteSpace(options.AzureRegion) && !string.IsNullOrWhiteSpace(options.AzureKey);

    public void Validate(SpeechOptions options, ValidateOptionsResultBuilder errors)
    {
        if (!IsConfigured(options))
        {
            errors.AddError("Speech:AzureRegion and Speech:AzureKey are required for AzureSpeech TTS.");
        }
    }

    public async Task<byte[]> SynthesizeAsync(
        SpeechOptions options,
        string locale,
        string voice,
        string text,
        CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(SpeechAudioProvider.HttpClientName);
        var endpoint = $"https://{options.AzureRegion}.tts.speech.microsoft.com/cognitiveservices/v1";
        using var message = new HttpRequestMessage(HttpMethod.Post, endpoint);
        message.Headers.Add("Ocp-Apim-Subscription-Key", options.AzureKey);
        message.Headers.Add("X-Microsoft-OutputFormat", AzureOutputFormat);
        message.Headers.UserAgent.ParseAdd("LangLab-TTS/1.0");

        var escapedText = SecurityElement.Escape(text) ?? text;
        var rawLang = string.IsNullOrWhiteSpace(locale) ? DefaultXmlLang : locale.Trim();
        var safeLang = SecurityElement.Escape(rawLang) ?? DefaultXmlLang;
        var safeVoice = SecurityElement.Escape(voice) ?? voice;
        var ssml = $"""<speak version='1.0' xml:lang='{safeLang}'><voice xml:lang='{safeLang}' name='{safeVoice}'>{escapedText}</voice></speak>""";
        message.Content = new StringContent(ssml, Encoding.UTF8, "application/ssml+xml");

        try
        {
            using var response = await client.SendAsync(message, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Azure Speech TTS returned HTTP {StatusCode} for voice {Voice}.",
                    (int)response.StatusCode,
                    voice);
                return [];
            }

            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Azure Speech TTS synthesis failed for voice {Voice}.", voice);
            return [];
        }
    }

    public Task<ModuleDependencyHealth> ProbeHealthAsync(
        SpeechOptions options,
        string dependencyName,
        CancellationToken cancellationToken) =>
        Task.FromResult(IsConfigured(options)
            ? new ModuleDependencyHealth(dependencyName, HealthStatusValues.Configured, 0, "Configuration present, no live request")
            : new ModuleDependencyHealth(dependencyName, HealthStatusValues.Unconfigured, 0, "Configuration incomplete"));
}
