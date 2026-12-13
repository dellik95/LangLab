using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure.AgentFramework;

/// <summary>
/// Controlled retry policy for transient AI provider failures (429 / 5xx / transient network errors)
/// with exponential backoff, jitter, real <c>Retry-After</c> support, and a strict guard preventing
/// retries once any tool with potential side effects has executed.
/// </summary>
public sealed class AiRetryPolicy
{
    private readonly AiRetryOptions _options;
    private readonly Func<TimeSpan, CancellationToken, Task> _delayAsync;
    private readonly Func<double> _randomNextDouble;

    public AiRetryPolicy(IOptions<AiGatewayOptions> gatewayOptions)
        : this(gatewayOptions.Value.Retry, Task.Delay, static () => Random.Shared.NextDouble())
    {
    }

    public AiRetryPolicy(
        AiRetryOptions options,
        Func<TimeSpan, CancellationToken, Task>? delayAsync = null,
        Func<double>? randomNextDouble = null)
    {
        _options = options ?? new AiRetryOptions();
        _delayAsync = delayAsync ?? Task.Delay;
        _randomNextDouble = randomNextDouble ?? (static () => Random.Shared.NextDouble());
    }

    public async Task<TResult> ExecuteAsync<TResult>(
        Func<int, CancellationToken, Task<TResult>> action,
        Func<bool> hasExecutedSideEffectTool,
        string providerName,
        string modelName,
        string correlationId,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var maxRetries = Math.Clamp(_options.MaxRetries, 0, 5);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await action(attempt, cancellationToken);
            }
            catch (Exception rawEx)
            {
                var classified = AiProviderExceptionClassifier.Classify(rawEx, providerName, cancellationToken);

                if (classified is not AiProviderException aiEx
                    || !AiProviderExceptionClassifier.IsTransient(aiEx)
                    || attempt >= maxRetries
                    || cancellationToken.IsCancellationRequested)
                {
                    if (!ReferenceEquals(classified, rawEx))
                    {
                        throw classified;
                    }

                    throw;
                }

                if (hasExecutedSideEffectTool())
                {
                    logger.LogWarning(
                        "Skipping AI retry because a tool was already invoked in this attempt: provider={Provider} model={Model} kind={Kind} traceId={TraceId}",
                        providerName, modelName, aiEx.Kind, correlationId);
                    throw aiEx;
                }

                var delay = ComputeDelay(attempt, aiEx.RetryAfterSeconds);
                logger.LogWarning(
                    "Transient AI provider failure ({Kind}, category={Category}); retrying attempt {NextAttempt}/{MaxRetries} after {DelayMs}ms: provider={Provider} model={Model} traceId={TraceId}",
                    aiEx.Kind, aiEx.DetailCategory ?? "transient", attempt + 1, maxRetries, (int)delay.TotalMilliseconds,
                    providerName, modelName, correlationId);

                await _delayAsync(delay, cancellationToken);
            }
        }
    }

    internal TimeSpan ComputeDelay(int attempt, int? retryAfterSeconds)
    {
        var maxDelayMs = Math.Max(100, _options.MaxDelayMs);

        if (retryAfterSeconds is > 0)
        {
            var headerMs = Math.Min((long)retryAfterSeconds.Value * 1000L, maxDelayMs);
            return TimeSpan.FromMilliseconds(headerMs);
        }

        var baseDelayMs = Math.Max(50, _options.BaseDelayMs);
        var expMs = baseDelayMs * Math.Pow(2, attempt);
        var clampedMs = Math.Min(expMs, maxDelayMs);
        var jitterFactor = Math.Clamp(_options.JitterFactor, 0d, 0.5d);

        // Symmetric jitter in [1 - jitterFactor, 1 + jitterFactor]
        var multiplier = 1d + ((_randomNextDouble() * 2d) - 1d) * jitterFactor;
        var finalMs = Math.Clamp(clampedMs * multiplier, 50d, maxDelayMs);
        return TimeSpan.FromMilliseconds(finalMs);
    }
}
