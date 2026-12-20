namespace LangLab.Ai.Infrastructure.Options;

public sealed class AiRetryOptions
{
    internal const int MinimumDelayMs = 50;

    public int MaxRetries { get; set; } = 2;
    public int BaseDelayMs { get; set; } = 500;
    public int MaxDelayMs { get; set; } = 10_000;
    public double JitterFactor { get; set; } = 0.25;
}
