using LangLab.Translation.Infrastructure.Options;
using LangLab.Translation.Domain.Constants;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Google.Apis.Auth.OAuth2;

using LangLab.Translation.Application.Features.Translation;
using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Entities;
using LangLab.Translation.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Translation.Infrastructure.Translation;

public abstract class CloudTranslationProvider(
    IHttpClientFactory clients,
    TranslationDbContext db,
    TranslationAdmission admission,
    IClock clock,
    ITranslationDelay delay,
    IOptions<TranslationOptions> executionOptions,
    ILogger logger) : ITranslationProvider
{
    private const decimal CharactersPerPriceUnit = 1_000_000m;

    public abstract string Name { get; }
    protected TranslationOptions Options => executionOptions.Value;
    public abstract TranslationProviderLimits Limits { get; }
    public abstract int CountUnits(string text);
    protected abstract string ResolveRegion(TranslationProviderSettings settings);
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

    public async Task<IReadOnlyList<Outcome<TranslationProviderResult>>> GenerateBatchAsync(
        Guid userId, IReadOnlyList<PreparedTranslation> batch, string traceId, TranslationProviderSettings settings,
        CancellationToken ct, TranslationExecutionContext? context = null)
    {
        IReadOnlyList<TranslateTextRequest> inputs = batch.Select(item => item.Request).ToArray();
        DomainFailure unavailable = new UnexpectedFailure(TranslationErrorCodes.TranslationProviderUnavailable, $"{Name} could not translate this input.");
        Outcome<TranslationProviderResult>[] MakeAll(DomainFailure error) =>
            inputs.Select(_ => new Outcome<TranslationProviderResult>(error)).ToArray();

        var execOpts = executionOptions.Value;
        var budget = context is not null
            ? new TranslationTimeBudget(context.DeadlineUtc)
            : TranslationTimeBudget.Start(clock, TimeSpan.FromSeconds(execOpts.InteractiveNmtBudgetSeconds));
        var configuredAttemptTimeout = TimeSpan.FromSeconds(Math.Min(settings.TimeoutSeconds, execOpts.InteractiveNmtAttemptTimeoutSeconds));
        var maxRetries = Math.Min(settings.RetryCount, Math.Max(0, execOpts.MaxNmtAttemptsPerProvider - 1));
        var operation = context?.OperationOverride ?? inputs[0].Operation;
        var region = ResolveRegion(settings);
        var totalUnits = inputs.Sum(x => CountUnits(x.Text));
        var commandRequestId = inputs[0].RequestId ?? string.Empty;
        var lastFailure = unavailable;

        for (var retry = 0; retry <= maxRetries; retry++)
        {
            ct.ThrowIfCancellationRequested();
            var attemptTimeout = budget.ClampTimeout(configuredAttemptTimeout, clock);
            if (attemptTimeout <= TimeSpan.Zero)
                return MakeAll(new UnexpectedFailure(TranslationErrorCodes.ProviderTimeout, $"{Name} exceeded the translation time budget."));

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(attemptTimeout);
            TranslationAttempt? attempt = null;
            var dispatched = false;
            var timer = Stopwatch.StartNew();
            TimeSpan? nextDelay = null;
            var shouldRetry = false;

            try
            {
                using var message = await RequestAsync(inputs, settings, timeout.Token);
                if (message is null) return MakeAll(unavailable);

                var reservation = await admission.ReserveAsync(new TranslationReservationRequest(
                    userId, Name, totalUnits, Limits.UnitType, operation, region,
                    commandRequestId, inputs.Count == 1 ? 0 : null, context?.IsAdminProbe == true), ct);
                if (reservation.Value is DomainFailure denied)
                    return MakeAll(denied);
                attempt = (TranslationAttempt)reservation.Value;

                attempt.MarkDispatched(clock.UtcNow);
                await db.SaveChangesAsync(ct);
                dispatched = true;

                using var client = clients.CreateClient("translation");
                using var response = await client.SendAsync(message, timeout.Token);
                if (!response.IsSuccessStatusCode)
                {
                    var kind = TranslationFailureClassifier.ClassifyHttpStatus(response.StatusCode);
                    var statusText = TranslationAttemptStatus.HttpError((int)response.StatusCode);
                    var elapsed = (int)timer.ElapsedMilliseconds;

                    if (kind == TranslationFailureKind.TerminalClientError)
                    {
                        attempt.Reject(statusText, elapsed, clock.UtcNow);
                        return MakeAll(ValidationFailure.ForField("text", $"{Name} rejected the translation request."));
                    }

                    if (kind == TranslationFailureKind.AuthOrRegion)
                    {
                        attempt.Reject(statusText, elapsed, clock.UtcNow);
                        logger.LogWarning("Translation provider {Provider} returned HTTP {StatusCode} in region {Region}; operator check required.",
                            Name, (int)response.StatusCode, region);
                        return MakeAll(unavailable);
                    }

                    if (kind == TranslationFailureKind.RateLimited)
                    {
                        attempt.Confirm(statusText, 0m, elapsed, clock.UtcNow);
                        var retryAfter = TranslationFailureClassifier.ReadRetryAfter(response.Headers, clock.UtcNow);
                        var retryAfterSeconds = Math.Max(1, (int)Math.Ceiling((retryAfter ?? TimeSpan.FromSeconds(TranslationLimits.ProviderRetrySeconds)).TotalSeconds));
                        lastFailure = new TooManyRequestsFailure(TranslationErrorCodes.ProviderRateLimited, $"{Name} rate limit reached.", retryAfterSeconds);
                        if (retry < maxRetries && retryAfter is { } wait && wait < budget.Remaining(clock))
                        {
                            nextDelay = wait;
                            shouldRetry = true;
                        }
                        else
                        {
                            return MakeAll(lastFailure);
                        }
                    }
                    else if (kind == TranslationFailureKind.TimeoutAfterSend)
                    {
                        attempt.MarkUnknown(elapsed, clock.UtcNow);
                        TranslationMetrics.RecordUncertainCost(Name, operation);
                        return MakeAll(new UnexpectedFailure(TranslationErrorCodes.ProviderTimeout, $"{Name} timed out after request dispatch."));
                    }
                    else
                    {
                        // 5xx transient server error
                        attempt.Confirm(statusText, 0m, elapsed, clock.UtcNow);
                        lastFailure = unavailable;
                        shouldRetry = retry < maxRetries;
                    }
                }
                else
                {
                    using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
                    var translations = Translations(json.RootElement);
                    if (translations.GetArrayLength() != inputs.Count)
                    {
                        attempt.Confirm(TranslationAttemptStatus.InvalidResponse, 0m, (int)timer.ElapsedMilliseconds, clock.UtcNow);
                        return MakeAll(new UnexpectedFailure(TranslationErrorCodes.SchemaValidationFailed, $"{Name} returned an invalid batch shape."));
                    }

                    DomainFailure badOutput = new UnexpectedFailure(TranslationErrorCodes.SchemaValidationFailed, $"{Name} returned an unusable translation.");
                    var results = MakeAll(badOutput);
                    var status = TranslationAttemptStatus.Success;
                    var totalCost = 0m;
                    for (int i = 0; i < inputs.Count; i++)
                    {
                        var translated = ReadText(translations[i])?.Trim();
                        if (string.IsNullOrEmpty(translated) || translated.Length > TranslationLimits.OutputMaxLength)
                        {
                            status = TranslationAttemptStatus.PartialFailure;
                            continue;
                        }
                        var units = CountUnits(inputs[i].Text);
                        var cost = units * settings.PricePerMillion / CharactersPerPriceUnit;
                        totalCost += cost;
                        results[i] = new TranslationProviderResult(new(translated, "", [], [], null, []),
                            Name, "", "standard", traceId, cost);
                    }
                    attempt.Confirm(status, totalCost, (int)timer.ElapsedMilliseconds, clock.UtcNow);
                    return results;
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                if (attempt is not null)
                    attempt.Confirm(TranslationAttemptStatus.Cancelled, 0m, (int)timer.ElapsedMilliseconds, clock.UtcNow);
                throw;
            }
            catch (OperationCanceledException)
            {
                if (attempt is null)
                    return MakeAll(new UnexpectedFailure(TranslationErrorCodes.ProviderTimeout, $"{Name} timed out before dispatch."));

                if (dispatched)
                {
                    // Timeout after dispatch leaves financial outcome uncertain — do not blindly re-charge.
                    attempt.MarkUnknown((int)timer.ElapsedMilliseconds, clock.UtcNow);
                    TranslationMetrics.RecordUncertainCost(Name, operation);
                }
                else
                {
                    attempt.Reject(TranslationAttemptStatus.Timeout, (int)timer.ElapsedMilliseconds, clock.UtcNow);
                }
                return MakeAll(new UnexpectedFailure(TranslationErrorCodes.ProviderTimeout, $"{Name} translation request timed out."));
            }
            catch (HttpRequestException) when (!ct.IsCancellationRequested)
            {
                if (attempt is null) return MakeAll(unavailable);
                if (dispatched)
                {
                    attempt.Confirm(TranslationAttemptStatus.ProviderError, 0m, (int)timer.ElapsedMilliseconds, clock.UtcNow);
                    shouldRetry = retry < maxRetries;
                    lastFailure = unavailable;
                }
                else
                {
                    attempt.Reject(TranslationAttemptStatus.ProviderError, (int)timer.ElapsedMilliseconds, clock.UtcNow);
                    shouldRetry = retry < maxRetries;
                    lastFailure = unavailable;
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && ex is
                JsonException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException or
                Google.Apis.Auth.OAuth2.Responses.TokenResponseException or IOException or FormatException or ArgumentException or System.Security.Cryptography.CryptographicException)
            {
                if (attempt is null) return MakeAll(unavailable);
                var isBadPayload = ex is JsonException or KeyNotFoundException or IndexOutOfRangeException;
                attempt.Confirm(isBadPayload ? TranslationAttemptStatus.InvalidResponse : TranslationAttemptStatus.ProviderError,
                    0m, (int)timer.ElapsedMilliseconds, clock.UtcNow);
                return MakeAll(isBadPayload
                    ? new UnexpectedFailure(TranslationErrorCodes.SchemaValidationFailed, $"{Name} returned a malformed response.")
                    : unavailable);
            }
            finally
            {
                if (attempt is not null)
                {
                    if (ct.IsCancellationRequested && TranslationAttemptStatus.IsInFlight(attempt.Status))
                        attempt.Confirm(TranslationAttemptStatus.Cancelled, 0m, (int)timer.ElapsedMilliseconds, clock.UtcNow);
                    await db.SaveChangesAsync(CancellationToken.None);
                    TranslationMetrics.RecordAttempt(Name, operation, attempt.Status, attempt.CostUsd, attempt.DurationMs);
                }
            }

            if (!shouldRetry) break;
            var backoff = nextDelay ?? TranslationFailureClassifier.ComputeBackoff(retry, Random.Shared.NextDouble());
            var clampedDelay = budget.ClampTimeout(backoff, clock);
            if (clampedDelay <= TimeSpan.Zero || clampedDelay < backoff && nextDelay is not null)
                return MakeAll(lastFailure);
            await delay.DelayAsync(clampedDelay, ct);
        }

        return MakeAll(lastFailure);
    }
}

public sealed class AzureTranslationProvider(
    IHttpClientFactory clients,
    TranslationDbContext db,
    TranslationAdmission admission,
    IOptions<TranslationOptions> config,
    IClock clock,
    ITranslationDelay delay,
    ILogger<AzureTranslationProvider> logger)
    : CloudTranslationProvider(clients, db, admission, clock, delay, config, logger)
{
    public override string Name => TranslationProviderNames.Azure;
    public override TranslationProviderLimits Limits { get; } = new(10, 10_000, TranslationUnitTypes.Utf16Chars);
    public override int CountUnits(string text) => text.Length;
    protected override IReadOnlyList<string> Directions => Options.Azure.Directions;
    protected override bool Configured => !string.IsNullOrWhiteSpace(Options.Azure.Key) &&
        TranslationEndpoints.RegionAllowed(Name, Options.Azure.Region);

    protected override string ResolveRegion(TranslationProviderSettings settings) =>
        string.IsNullOrEmpty(settings.Region) ? (Options.Azure.Region ?? "") : settings.Region;

    protected override Task<HttpRequestMessage?> RequestAsync(IReadOnlyList<TranslateTextRequest> inputs, TranslationProviderSettings settings, CancellationToken ct)
    {
        var key = Options.Azure.Key;
        if (string.IsNullOrWhiteSpace(key)) return Task.FromResult<HttpRequestMessage?>(null);
        var region = ResolveRegion(settings);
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

public sealed class GoogleTranslationProvider(
    IHttpClientFactory clients,
    TranslationDbContext db,
    TranslationAdmission admission,
    IOptions<TranslationOptions> config,
    ITokenAccess credential,
    IClock clock,
    ITranslationDelay delay,
    ILogger<GoogleTranslationProvider> logger)
    : CloudTranslationProvider(clients, db, admission, clock, delay, config, logger)
{
    public override string Name => TranslationProviderNames.Google;
    public override TranslationProviderLimits Limits { get; } = new(10, 5_000, TranslationUnitTypes.CodePoints);
    public override int CountUnits(string text) => text.EnumerateRunes().Count();
    protected override IReadOnlyList<string> Directions => Options.Google.Directions;
    protected override bool Configured => !string.IsNullOrWhiteSpace(Options.Google.Project) &&
        Options.Google.Location == GoogleTranslationOptions.EuLocation &&
        (Options.Google.UseApplicationDefaultCredentials || !string.IsNullOrWhiteSpace(Options.Google.ServiceAccountJson));

    protected override string ResolveRegion(TranslationProviderSettings settings) =>
        string.IsNullOrEmpty(settings.Region) ? Options.Google.Location : settings.Region;

    protected override async Task<HttpRequestMessage?> RequestAsync(IReadOnlyList<TranslateTextRequest> inputs, TranslationProviderSettings settings, CancellationToken ct)
    {
        var project = Options.Google.Project;
        if (string.IsNullOrWhiteSpace(project)) return null;
        var location = ResolveRegion(settings);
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
