using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Speech.Application.Features.Synthesis;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Speech.Infrastructure.Providers;

public sealed class OpenAiCompatibleSpeechProviderStrategy(
    IHttpClientFactory httpClientFactory,
    ILogger<OpenAiCompatibleSpeechProviderStrategy> logger) : ISpeechProviderStrategy
{
    private const string Mp3Format = "mp3";
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(2);

    public SpeechProviderKind ProviderKind => SpeechProviderKind.OpenAiCompatible;

    public bool IsConfigured(SpeechOptions options) => options.TryGetEndpoint(out _);

    public void Validate(SpeechOptions options, ValidateOptionsResultBuilder errors)
    {
        if (!IsConfigured(options))
        {
            errors.AddError("Speech:Endpoint must be an absolute HTTP(S) URL with a valid port for OpenAiCompatible TTS.");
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
        using var message = new HttpRequestMessage(HttpMethod.Post, options.Endpoint);
        if (!string.IsNullOrWhiteSpace(options.ApiKey))
        {
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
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

    public async Task<ModuleDependencyHealth> ProbeHealthAsync(
        SpeechOptions options,
        string dependencyName,
        CancellationToken cancellationToken)
    {
        if (!options.TryGetEndpoint(out var endpoint)
            || string.IsNullOrWhiteSpace(endpoint.IdnHost)
            || endpoint.Port is <= IPEndPoint.MinPort or > IPEndPoint.MaxPort)
        {
            return new ModuleDependencyHealth(dependencyName, HealthStatusValues.Unconfigured, 0, "Configuration incomplete");
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ProbeTimeout);
        var timer = Stopwatch.StartNew();
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(endpoint.IdnHost, endpoint.Port, timeout.Token);
            cancellationToken.ThrowIfCancellationRequested();
            return new ModuleDependencyHealth(dependencyName, HealthStatusValues.Healthy, timer.ElapsedMilliseconds, "TCP connection established");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new ModuleDependencyHealth(dependencyName, HealthStatusValues.Unavailable, timer.ElapsedMilliseconds, "Probe timed out");
        }
        catch (Exception ex) when (ex is SocketException or IOException or TimeoutException or ArgumentException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new ModuleDependencyHealth(dependencyName, HealthStatusValues.Unavailable, timer.ElapsedMilliseconds, "Connection failed");
        }
    }
}
