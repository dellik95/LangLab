using System.Net.Http.Headers;
using System.Security;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using LangLab.Speech.Application.Features.Synthesis;

namespace LangLab.Speech.Infrastructure.Providers;

public sealed class SpeechAudioProvider(IHttpClientFactory httpClientFactory, ILogger<SpeechAudioProvider> logger) : ISpeechAudioProvider
{
    public const string HttpClientName = "LangLabSpeechTts";
    private const string Mp3Format = "mp3";
    private const string AzureOutputFormat = "audio-24khz-96kbitrate-mono-mp3";
    public Task<byte[]> GenerateAsync(SpeechOptions opts, string locale, string voice, string text, CancellationToken ct) =>
        opts.Provider switch
        {
            SpeechProviderKind.OpenAiCompatible => SynthesizeOpenAiCompatibleAsync(opts, voice, text, ct),
            SpeechProviderKind.AzureSpeech => SynthesizeAzureAsync(opts, locale, voice, text, ct),
            _ => Task.FromResult(Array.Empty<byte>())
        };

    private async Task<byte[]> SynthesizeOpenAiCompatibleAsync(
        SpeechOptions opts,
        string voice,
        string text,
        CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        using var message = new HttpRequestMessage(HttpMethod.Post, opts.Endpoint);
        if (!string.IsNullOrWhiteSpace(opts.ApiKey))
        {
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opts.ApiKey);
        }

        var payload = JsonSerializer.Serialize(new
        {
            model = voice,
            voice,
            input = text,
            response_format = Mp3Format
        });

        message.Content = new StringContent(payload, Encoding.UTF8, "application/json");

        try
        {
            using var response = await client.SendAsync(message, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "OpenAI-compatible TTS returned HTTP {StatusCode} for voice {Voice}.",
                    (int)response.StatusCode,
                    voice);
                return [];
            }

            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "OpenAI-compatible TTS synthesis failed for voice {Voice}.", voice);
            return [];
        }
    }

    private async Task<byte[]> SynthesizeAzureAsync(
        SpeechOptions opts,
        string xmlLang,
        string voice,
        string text,
        CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        var endpoint = $"https://{opts.AzureRegion}.tts.speech.microsoft.com/cognitiveservices/v1";
        using var message = new HttpRequestMessage(HttpMethod.Post, endpoint);
        message.Headers.Add("Ocp-Apim-Subscription-Key", opts.AzureKey);
        message.Headers.Add("X-Microsoft-OutputFormat", AzureOutputFormat);
        message.Headers.UserAgent.ParseAdd("LangLab-TTS/1.0");

        var escapedText = SecurityElement.Escape(text) ?? text;
        var rawLang = string.IsNullOrWhiteSpace(xmlLang) ? "es-ES" : xmlLang.Trim();
        var safeLang = SecurityElement.Escape(rawLang) ?? "es-ES";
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

}
