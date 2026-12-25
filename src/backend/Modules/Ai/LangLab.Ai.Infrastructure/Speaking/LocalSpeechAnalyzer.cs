using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LangLab.Ai.Application.Features.Speaking;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Options;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Speaking;

internal sealed class LocalSpeechAnalyzer(HttpClient client, IOptions<SpeechAnalysisOptions> options) : ISpeechAnalyzer
{
    public async Task<Outcome<SpeechAnalysis>> AnalyzeAsync(byte[] audio, string language, string expected, CancellationToken ct)
    {
        DomainFailure unavailable = new UnexpectedFailure(AiErrorCodes.SpeechUnavailable,
            "Speech recognition is unavailable. Try again or use text practice.");
        if (string.IsNullOrWhiteSpace(options.Value.Endpoint)) return unavailable;

        using var form = new MultipartFormDataContent
        {
            { new StringContent(language), "language" },
            { new StringContent(expected), "expected" },
            { new ByteArrayContent(audio), "audio", "recording" }
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSeconds));
        try
        {
            using var response = await client.PostAsync(options.Value.Endpoint, form, timeout.Token);
            if (response.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.BadRequest)
                return (DomainFailure)ValidationFailure.ForField("audio", "Could not recognize speech. Try a shorter, clearer recording.",
                    AiErrorCodes.SpeechAudioInvalidFormat);
            if (!response.IsSuccessStatusCode) return unavailable;

            var result = await response.Content.ReadFromJsonAsync<AnalysisResponse>(timeout.Token);
            if (result is not { Accuracy: >= 0 and <= 100, Fluency: null or (>= 0 and <= 100) } ||
                string.IsNullOrWhiteSpace(result.Transcript) || result.Transcript.Length > AiLimits.SpeechTranscriptMaxLength)
                return unavailable;
            return new SpeechAnalysis(result.Transcript.Trim(), result.Accuracy.Value, result.Fluency);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or JsonException or IOException)
        {
            return unavailable;
        }
    }

    private sealed record AnalysisResponse(string? Transcript, int? Accuracy, int? Fluency);
}
