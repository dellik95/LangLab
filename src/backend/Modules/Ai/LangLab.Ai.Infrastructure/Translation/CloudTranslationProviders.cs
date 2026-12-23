using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Domain.Constants;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Google.Apis.Auth.OAuth2;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.Translation;

public abstract class CloudTranslationProvider(IHttpClientFactory clients, AiDbContext db, TranslationAdmission admission) : ITranslationProvider
{
    private const int RetryStepMilliseconds = 200;
    private const decimal CharactersPerPriceUnit = 1_000_000m;

    public abstract string Name { get; }
    protected abstract Task<HttpRequestMessage?> RequestAsync(IReadOnlyList<TranslateTextRequest> inputs, TranslationProviderSettings settings, CancellationToken ct);
    protected abstract JsonElement Translations(JsonElement body);
    protected abstract string? ReadText(JsonElement item);
    protected abstract IReadOnlyList<string> Directions { get; }
    protected abstract bool Configured { get; }

    public bool IsReady(TranslationProviderSettings settings) =>
        Configured && TranslationEndpoints.Matches(Name, settings.Endpoint) &&
        TranslationEndpoints.RegionAllowed(Name, settings.Region);

    public bool Supports(TranslateTextRequest input) =>
        input.Operation == TranslationOperations.Plain && string.IsNullOrEmpty(input.Context) &&
        (Directions.Count == 0 || Directions.Contains($"{input.SourceLanguage}>{input.TargetLanguage}"));

    public async Task<IReadOnlyList<Outcome<AgentRunResult<TranslationAgentOutput>>>> GenerateBatchAsync(
        Guid userId, IReadOnlyList<PreparedTranslation> batch, string traceId, TranslationProviderSettings settings, CancellationToken ct)
    {
        IReadOnlyList<TranslateTextRequest> inputs = batch.Select(item => item.Request).ToArray();
        DomainFailure unavailable = new UnexpectedFailure(AiErrorCodes.TranslationProviderUnavailable, $"{Name} could not translate this input.");
        var failures = inputs.Select(_ => new Outcome<AgentRunResult<TranslationAgentOutput>>(unavailable)).ToArray();

        for (var retry = 0; retry <= settings.RetryCount; retry++)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
            TranslationAttempt? attempt = null;
            var timer = Stopwatch.StartNew();
            try
            {
                using var message = await RequestAsync(inputs, settings, timeout.Token);
                if (message is null) return failures;
                var reservation = await admission.ReserveAsync(userId, Name, inputs.Sum(x => x.Text.Length), ct);
                if (reservation.Value is DomainFailure denied)
                    return inputs.Select(_ => new Outcome<AgentRunResult<TranslationAgentOutput>>(denied)).ToArray();
                attempt = (TranslationAttempt)reservation.Value;

                using var client = clients.CreateClient("translation");
                using var response = await client.SendAsync(message, timeout.Token);
                if (!response.IsSuccessStatusCode)
                {
                    attempt.Status = TranslationAttemptStatus.HttpError((int)response.StatusCode);
                    if ((int)response.StatusCode < (int)HttpStatusCode.InternalServerError && response.StatusCode != HttpStatusCode.RequestTimeout) return failures;
                }
                else
                {
                    using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
                    var translations = Translations(json.RootElement);
                    if (translations.GetArrayLength() != inputs.Count)
                    {
                        attempt.Status = TranslationAttemptStatus.InvalidResponse;
                        return failures;
                    }
                    var results = failures.ToArray();
                    attempt.Status = TranslationAttemptStatus.Success;
                    for (int i = 0; i < inputs.Count; i++)
                    {
                        var translated = ReadText(translations[i])?.Trim();
                        if (string.IsNullOrEmpty(translated) || translated.Length > AiLimits.TranslationOutputMaxLength)
                        {
                            attempt.Status = TranslationAttemptStatus.PartialFailure;
                            continue;
                        }
                        var cost = inputs[i].Text.Length * settings.PricePerMillion / CharactersPerPriceUnit;
                        attempt.CostUsd += cost;
                        results[i] = new AgentRunResult<TranslationAgentOutput>(new(translated, "", [], [], null, []),
                            "standard", Name, "", "", 0, 0, cost, traceId, false);
                    }
                    return results;
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or
                OperationCanceledException or JsonException or InvalidOperationException or KeyNotFoundException or
                IndexOutOfRangeException or Google.Apis.Auth.OAuth2.Responses.TokenResponseException or IOException or FormatException or ArgumentException or System.Security.Cryptography.CryptographicException)
            {
                if (attempt is null) return failures;
                attempt.Status = ex is OperationCanceledException ? TranslationAttemptStatus.Timeout : TranslationAttemptStatus.ProviderError;
            }
            finally
            {
                if (attempt is not null)
                {
                    if (ct.IsCancellationRequested) attempt.Status = TranslationAttemptStatus.Cancelled;
                    attempt.DurationMs = (int)timer.ElapsedMilliseconds;
                    await db.SaveChangesAsync(CancellationToken.None);
                }
            }
            if (retry < settings.RetryCount) await Task.Delay(TimeSpan.FromMilliseconds(RetryStepMilliseconds * (retry + 1)), ct);
        }
        return failures;
    }

}

public sealed class AzureTranslationProvider(IHttpClientFactory clients, AiDbContext db, TranslationAdmission admission, IOptions<TranslationOptions> config)
    : CloudTranslationProvider(clients, db, admission)
{
    public override string Name => TranslationProviderNames.Azure;
    protected override IReadOnlyList<string> Directions => config.Value.Azure.Directions;
    protected override bool Configured => !string.IsNullOrWhiteSpace(config.Value.Azure.Key) &&
        TranslationEndpoints.RegionAllowed(Name, config.Value.Azure.Region);

    protected override Task<HttpRequestMessage?> RequestAsync(IReadOnlyList<TranslateTextRequest> inputs, TranslationProviderSettings settings, CancellationToken ct)
    {
        var key = config.Value.Azure.Key;
        if (string.IsNullOrWhiteSpace(key)) return Task.FromResult<HttpRequestMessage?>(null);
        var region = string.IsNullOrEmpty(settings.Region) ? config.Value.Azure.Region : settings.Region;
        var endpoint = TranslationEndpoints.Resolve(Name, settings.Endpoint);
        var message = new HttpRequestMessage(HttpMethod.Post,
            $"{endpoint}/translate?api-version=3.0&from={Uri.EscapeDataString(inputs[0].SourceLanguage)}&to={Uri.EscapeDataString(inputs[0].TargetLanguage)}")
        { Content = JsonContent.Create(inputs.Select(x => new { x.Text })) };
        message.Headers.Add("Ocp-Apim-Subscription-Key", key);
        if (!string.IsNullOrWhiteSpace(region)) message.Headers.Add("Ocp-Apim-Subscription-Region", region);
        return Task.FromResult<HttpRequestMessage?>(message);
    }

    protected override JsonElement Translations(JsonElement body) => body;
    protected override string? ReadText(JsonElement item) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty("translations", out var values) && values.ValueKind == JsonValueKind.Array && values.GetArrayLength() > 0 &&
        values[0].TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String ? text.GetString() : null;
}

public sealed class GoogleTranslationToken(IOptions<TranslationOptions> config) : ITokenAccess
{
    private ITokenAccess? credential;

    public async Task<string> GetAccessTokenForRequestAsync(string? authUri = null, CancellationToken cancellationToken = default)
    {
        if (credential is null)
        {
            var secret = config.Value.Google.ServiceAccountJson;
            var loaded = string.IsNullOrWhiteSpace(secret) ? await GoogleCredential.GetApplicationDefaultAsync(cancellationToken)
                : CredentialFactory.FromJson<ServiceAccountCredential>(secret).ToGoogleCredential();
            Interlocked.CompareExchange(ref credential, loaded.CreateScoped("https://www.googleapis.com/auth/cloud-translation"), null);
        }
        return await credential.GetAccessTokenForRequestAsync(cancellationToken: cancellationToken);
    }
}

public sealed class GoogleTranslationProvider(IHttpClientFactory clients, AiDbContext db, TranslationAdmission admission, IOptions<TranslationOptions> config, ITokenAccess credential)
    : CloudTranslationProvider(clients, db, admission)
{
    public override string Name => TranslationProviderNames.Google;
    protected override IReadOnlyList<string> Directions => config.Value.Google.Directions;
    protected override bool Configured => !string.IsNullOrWhiteSpace(config.Value.Google.Project) &&
        config.Value.Google.Location == GoogleTranslationOptions.EuLocation &&
        (config.Value.Google.UseApplicationDefaultCredentials || !string.IsNullOrWhiteSpace(config.Value.Google.ServiceAccountJson));
    protected override async Task<HttpRequestMessage?> RequestAsync(IReadOnlyList<TranslateTextRequest> inputs, TranslationProviderSettings settings, CancellationToken ct)
    {
        var project = config.Value.Google.Project;
        if (string.IsNullOrWhiteSpace(project)) return null;
        var location = string.IsNullOrEmpty(settings.Region) ? config.Value.Google.Location : settings.Region;
        var token = await credential.GetAccessTokenForRequestAsync(cancellationToken: ct);
        var message = new HttpRequestMessage(HttpMethod.Post,
            $"{TranslationEndpoints.Resolve(Name, settings.Endpoint)}/v3/projects/{Uri.EscapeDataString(project)}/locations/{Uri.EscapeDataString(location)}:translateText")
        { Content = JsonContent.Create(new { contents = inputs.Select(x => x.Text), sourceLanguageCode = inputs[0].SourceLanguage,
            targetLanguageCode = inputs[0].TargetLanguage, mimeType = "text/plain" }) };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return message;
    }

    protected override JsonElement Translations(JsonElement body) => body.GetProperty("translations");
    protected override string? ReadText(JsonElement item) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty("translatedText", out var text) && text.ValueKind == JsonValueKind.String ? text.GetString() : null;
}
