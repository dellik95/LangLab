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
using Microsoft.Extensions.Configuration;

namespace LangLab.Ai.Infrastructure.Translation;

public abstract class CloudTranslationProvider(IHttpClientFactory clients, AiDbContext db, ITranslationStore store) : ITranslationProvider
{
    public abstract string Name { get; }
    protected abstract Task<HttpRequestMessage?> RequestAsync(IReadOnlyList<TranslateTextRequest> inputs, TranslationProviderSettings settings, CancellationToken ct);
    protected abstract JsonElement Translations(JsonElement body);
    protected abstract string? ReadText(JsonElement item);
    public bool Supports(TranslateTextRequest input) => string.IsNullOrEmpty(input.Context);

    public async Task<IReadOnlyList<Outcome<AgentRunResult<TranslationAgentOutput>>>> GenerateBatchAsync(
        Guid userId, IReadOnlyList<TranslateTextRequest> inputs, string traceId, TranslationProviderSettings settings, CancellationToken ct)
    {
        DomainFailure unavailable = new UnexpectedFailure("translation_provider_unavailable", $"{Name} could not translate this input.");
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
                attempt = await ReserveAsync(inputs.Sum(x => x.Text.Length), settings, ct);
                if (attempt is null) return failures;

                using var client = clients.CreateClient("translation");
                using var response = await client.SendAsync(message, timeout.Token);
                if (!response.IsSuccessStatusCode)
                {
                    attempt.Status = $"http_{(int)response.StatusCode}";
                    if ((int)response.StatusCode < 500 && response.StatusCode != HttpStatusCode.RequestTimeout) return failures;
                }
                else
                {
                    using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
                    var translations = Translations(json.RootElement);
                    if (translations.GetArrayLength() != inputs.Count)
                    {
                        attempt.Status = "invalid_response";
                        return failures;
                    }
                    var results = failures.ToArray();
                    attempt.Status = "success";
                    for (int i = 0; i < inputs.Count; i++)
                    {
                        var translated = ReadText(translations[i])?.Trim();
                        if (string.IsNullOrEmpty(translated) || translated.Length > AiLimits.TranslationOutputMaxLength)
                        {
                            attempt.Status = "partial_failure";
                            continue;
                        }
                        var cost = inputs[i].Text.Length * settings.PricePerMillion / 1000000m;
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
                attempt.Status = ex is OperationCanceledException ? "timeout" : "provider_error";
            }
            finally
            {
                if (attempt is not null)
                {
                    if (ct.IsCancellationRequested) attempt.Status = "cancelled";
                    attempt.DurationMs = (int)timer.ElapsedMilliseconds;
                    await db.SaveChangesAsync(CancellationToken.None);
                }
            }
            if (retry < settings.RetryCount) await Task.Delay(TimeSpan.FromMilliseconds(200 * (retry + 1)), ct);
        }
        return failures;
    }

    private async Task<TranslationAttempt?> ReserveAsync(int characters, TranslationProviderSettings settings, CancellationToken ct)
    {
        await using var lease = await store.LockAsync(Guid.Empty, "provider-" + Name, ct);
        var now = DateTimeOffset.UtcNow;
        var attempts = db.Set<TranslationAttempt>().Where(x => x.Provider == Name);
        var month = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        if (settings.MonthlyCharacterLimit > 0 &&
            await attempts.Where(x => x.StartedAtUtc >= month).SumAsync(x => (long)x.Characters, ct) + characters > settings.MonthlyCharacterLimit)
            return null;
        if (settings.RequestsPerMinute > 0 &&
            await attempts.CountAsync(x => x.StartedAtUtc > now.AddMinutes(-1), ct) >= settings.RequestsPerMinute)
            return null;
        if (settings.CircuitFailures > 0)
        {
            var recent = await attempts.Where(x => x.StartedAtUtc > now.AddSeconds(-settings.CircuitSeconds) && x.Status != "pending")
                .OrderByDescending(x => x.StartedAtUtc).Take(settings.CircuitFailures).Select(x => x.Status).ToListAsync(ct);
            if (recent.Count == settings.CircuitFailures && recent.All(x => x != "success")) return null;
        }
        var attempt = new TranslationAttempt { Provider = Name, StartedAtUtc = now, Characters = characters };
        db.Add(attempt);
        await db.SaveChangesAsync(ct);
        return attempt;
    }
}

public sealed class AzureTranslationProvider(IHttpClientFactory clients, AiDbContext db, ITranslationStore store, IConfiguration config)
    : CloudTranslationProvider(clients, db, store)
{
    public override string Name => "Azure";

    protected override Task<HttpRequestMessage?> RequestAsync(IReadOnlyList<TranslateTextRequest> inputs, TranslationProviderSettings settings, CancellationToken ct)
    {
        var key = config["Translation:Azure:Key"];
        if (string.IsNullOrWhiteSpace(key)) return Task.FromResult<HttpRequestMessage?>(null);
        var region = string.IsNullOrEmpty(settings.Region) ? config["Translation:Azure:Region"] : settings.Region;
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

public sealed class GoogleTranslationToken(IConfiguration config) : ITokenAccess
{
    private ITokenAccess? credential;

    public async Task<string> GetAccessTokenForRequestAsync(string? authUri = null, CancellationToken cancellationToken = default)
    {
        if (credential is null)
        {
            var secret = config["Translation:Google:ServiceAccountJson"];
            var loaded = string.IsNullOrWhiteSpace(secret) ? await GoogleCredential.GetApplicationDefaultAsync(cancellationToken)
                : CredentialFactory.FromJson<ServiceAccountCredential>(secret).ToGoogleCredential();
            Interlocked.CompareExchange(ref credential, loaded.CreateScoped("https://www.googleapis.com/auth/cloud-translation"), null);
        }
        return await credential.GetAccessTokenForRequestAsync(cancellationToken: cancellationToken);
    }
}

public sealed class GoogleTranslationProvider(IHttpClientFactory clients, AiDbContext db, ITranslationStore store, IConfiguration config, ITokenAccess credential)
    : CloudTranslationProvider(clients, db, store)
{
    public override string Name => "Google";
    protected override async Task<HttpRequestMessage?> RequestAsync(IReadOnlyList<TranslateTextRequest> inputs, TranslationProviderSettings settings, CancellationToken ct)
    {
        var project = config["Translation:Google:Project"];
        if (string.IsNullOrWhiteSpace(project)) return null;
        var location = string.IsNullOrEmpty(settings.Region) ? "europe-west1" : settings.Region;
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
