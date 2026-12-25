using System.ClientModel;
using System.ClientModel.Primitives;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Azure;
using LangLab.Ai.Application.Common.Abstractions;

namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Provider-aware exception classifier for all <see cref="Microsoft.Extensions.AI.IChatClient"/> implementations.
/// Extracts real <c>Retry-After</c> headers, classifies transient vs non-transient failures, and preserves
/// configuration/programming bugs instead of masking them as <see cref="AiProviderErrorKind.Unavailable"/>.
/// </summary>
public static class AiProviderExceptionClassifier
{
    public const int DefaultRateLimitRetryAfterSeconds = 30;
    private const int MaxRetryAfterSeconds = 300;

    public static Exception Classify(
        Exception exception,
        string providerName,
        CancellationToken callerCancellationToken)
    {
        if (exception is AiProviderException)
        {
            return exception;
        }

        if (exception is OperationCanceledException)
        {
            return callerCancellationToken.IsCancellationRequested
                ? exception
                : new AiProviderException(
                    AiProviderErrorKind.TimedOut,
                    "AI provider request timed out.",
                    innerException: exception,
                    detailCategory: "timeout");
        }

        if (exception is JsonException)
        {
            return new AiProviderException(
                AiProviderErrorKind.InvalidOutput,
                "AI provider returned malformed JSON.",
                innerException: exception,
                detailCategory: "json_deserialization_failed");
        }

        // Preserve programming & configuration errors verbatim instead of masking as Unavailable.
        if (IsProgrammingOrConfigurationError(exception))
        {
            return exception;
        }

        var statusCode = TryExtractHttpStatusCode(exception);
        if (statusCode == 429)
        {
            var retryAfter = TryExtractRetryAfterSeconds(exception) ?? DefaultRateLimitRetryAfterSeconds;
            return new AiProviderException(
                AiProviderErrorKind.RateLimited,
                $"AI provider '{providerName}' rate limit exceeded (HTTP 429).",
                retryAfterSeconds: retryAfter,
                innerException: exception,
                detailCategory: $"{NormalizeProvider(providerName)}_rate_limited");
        }

        if (statusCode == 408 || statusCode == 504)
        {
            return new AiProviderException(
                AiProviderErrorKind.TimedOut,
                $"AI provider '{providerName}' timed out (HTTP {statusCode}).",
                innerException: exception,
                detailCategory: $"{NormalizeProvider(providerName)}_http_timeout");
        }

        // 400/401/403/404 are configuration, auth, or malformed request issues — do not mask as Unavailable!
        if (statusCode is 400 or 401 or 403 or 404 or 422)
        {
            // Azure OpenAI content filter can surface as HTTP 400 with "content_filter" code.
            if (statusCode == 400 && IsProviderContentFilter(exception))
            {
                return new AiProviderException(
                    AiProviderErrorKind.Refused,
                    $"AI provider '{providerName}' refused request via content filter.",
                    innerException: exception,
                    detailCategory: $"{NormalizeProvider(providerName)}_content_filter");
            }

            return new InvalidOperationException(
                $"AI provider '{providerName}' rejected request with HTTP {statusCode}. Check endpoint, model/deployment, credentials, and request payload.",
                exception);
        }

        if (statusCode is >= 500 and < 600)
        {
            var retryAfter = TryExtractRetryAfterSeconds(exception);
            return new AiProviderException(
                AiProviderErrorKind.Unavailable,
                $"AI provider '{providerName}' returned server error (HTTP {statusCode}).",
                retryAfterSeconds: retryAfter,
                innerException: exception,
                detailCategory: $"{NormalizeProvider(providerName)}_http_{statusCode}");
        }

        if (IsTransientNetworkException(exception))
        {
            return new AiProviderException(
                AiProviderErrorKind.Unavailable,
                $"AI provider '{providerName}' network error: {exception.GetType().Name}.",
                innerException: exception,
                detailCategory: $"{NormalizeProvider(providerName)}_network_error");
        }

        // Fallback: inspect inner exception before treating unknown non-HTTP error as non-provider bug.
        if (exception.InnerException is not null)
        {
            var innerClassified = Classify(exception.InnerException, providerName, callerCancellationToken);
            if (innerClassified is AiProviderException)
            {
                return innerClassified;
            }
        }

        // Unknown non-SDK, non-network exceptions are likely application/programming errors: let them propagate clearly.
        return exception;
    }

    public static bool IsTransient(AiProviderException exception) =>
        exception.Kind is AiProviderErrorKind.RateLimited or AiProviderErrorKind.Unavailable or AiProviderErrorKind.TimedOut;

    public static int? TryExtractRetryAfterSeconds(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is ClientResultException clientEx)
            {
                var response = clientEx.GetRawResponse();
                if (response is not null)
                {
                    var fromPipeline = TryExtractRetryAfterFromHeaders(response.Headers);
                    if (fromPipeline.HasValue)
                    {
                        return fromPipeline.Value;
                    }
                }
            }

            if (current is RequestFailedException azureEx)
            {
                var response = azureEx.GetRawResponse();
                if (response is not null)
                {
                    if (response.Headers.TryGetValue("Retry-After", out var ra) &&
                        TryParseRetryAfterHeaderValue(ra, out var parsedRa))
                    {
                        return ClampRetryAfter(parsedRa);
                    }

                    if (response.Headers.TryGetValue("retry-after-ms", out var raMs) &&
                        TryParseMillisecondsHeader(raMs, out var parsedMs))
                    {
                        return ClampRetryAfter(parsedMs);
                    }

                    if (response.Headers.TryGetValue("x-ms-retry-after-ms", out var xMsRa) &&
                        TryParseMillisecondsHeader(xMsRa, out var parsedXMs))
                    {
                        return ClampRetryAfter(parsedXMs);
                    }
                }
            }

            // Support custom IChatClient exceptions exposing RetryAfter (TimeSpan/int/double) in Exception.Data
            if (current.Data.Contains("Retry-After") &&
                TryParseRetryAfterHeaderValue(current.Data["Retry-After"]?.ToString(), out var fromData))
            {
                return ClampRetryAfter(fromData);
            }
        }

        return null;
    }

    private static int? TryExtractRetryAfterFromHeaders(PipelineResponseHeaders headers)
    {
        if (headers.TryGetValue("Retry-After", out var retryAfter) &&
            TryParseRetryAfterHeaderValue(retryAfter, out var seconds))
        {
            return ClampRetryAfter(seconds);
        }

        if (headers.TryGetValue("retry-after-ms", out var retryAfterMs) &&
            TryParseMillisecondsHeader(retryAfterMs, out var msSeconds))
        {
            return ClampRetryAfter(msSeconds);
        }

        if (headers.TryGetValue("x-ms-retry-after-ms", out var xMsRetryAfterMs) &&
            TryParseMillisecondsHeader(xMsRetryAfterMs, out var xMsSeconds))
        {
            return ClampRetryAfter(xMsSeconds);
        }

        if (headers.TryGetValue("x-ratelimit-reset-requests", out var resetRequests) &&
            TryParseDurationSeconds(resetRequests, out var resetSeconds))
        {
            return ClampRetryAfter(resetSeconds);
        }

        return null;
    }

    internal static bool TryParseRetryAfterHeaderValue(string? rawValue, out int seconds)
    {
        seconds = 0;
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return false;
        }

        var trimmed = rawValue.Trim();
        if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intSeconds) && intSeconds >= 0)
        {
            seconds = Math.Max(1, intSeconds);
            return true;
        }

        if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleSeconds) && doubleSeconds >= 0)
        {
            seconds = Math.Max(1, (int)Math.Ceiling(doubleSeconds));
            return true;
        }

        if (DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
        {
            var delta = date - DateTimeOffset.UtcNow;
            seconds = Math.Max(1, (int)Math.Ceiling(delta.TotalSeconds));
            return true;
        }

        return false;
    }

    private static bool TryParseMillisecondsHeader(string? rawValue, out int seconds)
    {
        seconds = 0;
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return false;
        }

        if (double.TryParse(rawValue.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var ms) && ms >= 0)
        {
            seconds = Math.Max(1, (int)Math.Ceiling(ms / 1000d));
            return true;
        }

        return false;
    }

    private static bool TryParseDurationSeconds(string? rawValue, out int seconds)
    {
        seconds = 0;
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return false;
        }

        var trimmed = rawValue.Trim().ToLowerInvariant();
        if (trimmed.EndsWith("ms", StringComparison.Ordinal) &&
            double.TryParse(trimmed[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out var ms))
        {
            seconds = Math.Max(1, (int)Math.Ceiling(ms / 1000d));
            return true;
        }

        if (trimmed.EndsWith('s') &&
            double.TryParse(trimmed[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var sec))
        {
            seconds = Math.Max(1, (int)Math.Ceiling(sec));
            return true;
        }

        return false;
    }

    private static int ClampRetryAfter(int seconds) => Math.Clamp(seconds, 1, MaxRetryAfterSeconds);

    private static int? TryExtractHttpStatusCode(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case ClientResultException clientEx when clientEx.Status > 0:
                    return clientEx.Status;
                case RequestFailedException azureEx when azureEx.Status > 0:
                    return azureEx.Status;
                case HttpRequestException httpEx when httpEx.StatusCode.HasValue:
                    return (int)httpEx.StatusCode.Value;
            }
        }

        return null;
    }

    private static bool IsProviderContentFilter(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current.Message.Contains("content_filter", StringComparison.OrdinalIgnoreCase) ||
                current.Message.Contains("content_policy", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsProgrammingOrConfigurationError(Exception exception) =>
        exception is ArgumentException
            or InvalidOperationException
            or NotSupportedException
            or NotImplementedException
            or UriFormatException
            or FormatException
            or KeyNotFoundException;

    private static bool IsTransientNetworkException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is HttpRequestException { StatusCode: null }
                or SocketException
                or IOException
                or TimeoutException)
            {
                return true;
            }
        }

        return false;
    }

    private static string NormalizeProvider(string? providerName) =>
        string.IsNullOrWhiteSpace(providerName)
            ? "chat_client"
            : providerName.Trim().ToLowerInvariant();
}
