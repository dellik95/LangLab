using System.Net;
using System.Net.Http.Headers;
using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Translation.Application.Features.Translation;

public interface ITranslationExecutionOptions
{
    int InteractiveNmtBudgetSeconds { get; }
    int InteractiveNmtAttemptTimeoutSeconds { get; }
    int MaxNmtAttemptsPerProvider { get; }
    int AiBudgetSeconds { get; }
    int TicketWaitMaxSeconds { get; }
    int AttemptRecoveryCutoffSeconds { get; }
}

public sealed class DefaultTranslationExecutionOptions : ITranslationExecutionOptions
{
    public static readonly DefaultTranslationExecutionOptions Instance = new();
    public int InteractiveNmtBudgetSeconds => 10;
    public int InteractiveNmtAttemptTimeoutSeconds => 4;
    public int MaxNmtAttemptsPerProvider => 2;
    public int AiBudgetSeconds => 30;
    public int TicketWaitMaxSeconds => 6;
    public int AttemptRecoveryCutoffSeconds => 120;
}

public interface ITranslationDelay
{
    Task DelayAsync(TimeSpan delay, CancellationToken ct);
}

public sealed class SystemTranslationDelay : ITranslationDelay
{
    public static readonly SystemTranslationDelay Instance = new();
    public Task DelayAsync(TimeSpan delay, CancellationToken ct) =>
        delay <= TimeSpan.Zero ? Task.CompletedTask : Task.Delay(delay, ct);
}

public readonly record struct TranslationTimeBudget(DateTimeOffset DeadlineUtc)
{
    public static TranslationTimeBudget Start(IClock clock, TimeSpan total) =>
        new(clock.UtcNow + total);

    public TimeSpan Remaining(IClock clock)
    {
        var left = DeadlineUtc - clock.UtcNow;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    public bool IsExpired(IClock clock) => clock.UtcNow >= DeadlineUtc;

    public TimeSpan ClampTimeout(TimeSpan configured, IClock clock)
    {
        var remaining = Remaining(clock);
        if (remaining <= TimeSpan.Zero) return TimeSpan.Zero;
        return configured < remaining ? configured : remaining;
    }
}

public sealed record TranslationExecutionContext(
    DateTimeOffset DeadlineUtc,
    bool IsAdminProbe = false,
    string? OperationOverride = null);

public enum TranslationFailureKind
{
    Transient,
    RateLimited,
    AuthOrRegion,
    TimeoutAfterSend,
    InvalidOutput,
    TerminalClientError,
    Cancelled
}

public static class TranslationFailureClassifier
{
    private static readonly TimeSpan InitialBackoff = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromSeconds(2);

    public static TranslationFailureKind ClassifyHttpStatus(HttpStatusCode statusCode) => (int)statusCode switch
    {
        400 => TranslationFailureKind.TerminalClientError,
        401 or 403 => TranslationFailureKind.AuthOrRegion,
        408 => TranslationFailureKind.TimeoutAfterSend,
        429 => TranslationFailureKind.RateLimited,
        >= 500 => TranslationFailureKind.Transient,
        _ => TranslationFailureKind.TerminalClientError
    };

    public static TimeSpan? ReadRetryAfter(HttpResponseHeaders? headers, DateTimeOffset nowUtc)
    {
        var retryAfter = headers?.RetryAfter;
        if (retryAfter is null) return null;
        if (retryAfter.Delta is { } delta && delta > TimeSpan.Zero) return delta;
        if (retryAfter.Date is { } date)
        {
            var diff = date - nowUtc;
            return diff > TimeSpan.Zero ? diff : TimeSpan.Zero;
        }
        return null;
    }

    public static TimeSpan ComputeBackoff(int retryIndex, double jitterSample = 0.5)
    {
        var clampedJitter = Math.Clamp(jitterSample, 0.0, 1.0);
        var expMs = InitialBackoff.TotalMilliseconds * Math.Pow(2, Math.Max(0, retryIndex));
        var jitterFactor = 0.75 + (clampedJitter * 0.5); // [0.75, 1.25]
        var ms = Math.Min(MaxBackoff.TotalMilliseconds, expMs * jitterFactor);
        return TimeSpan.FromMilliseconds(ms);
    }
}
