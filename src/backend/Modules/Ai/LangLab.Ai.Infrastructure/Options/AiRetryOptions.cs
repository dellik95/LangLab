namespace LangLab.Ai.Infrastructure.Options;

public sealed class AiRetryOptions
{
    internal bool IsValid => MaxRetries is >= 0 and <= 5 && BaseDelayMs >= 50
        && MaxDelayMs >= Math.Max(100, BaseDelayMs) && JitterFactor is >= 0 and <= 0.5;

    public int MaxRetries { get; set; } = 2;
    public int BaseDelayMs { get; set; } = 500;
    public int MaxDelayMs { get; set; } = 10_000;
    public double JitterFactor { get; set; } = 0.25;
}
