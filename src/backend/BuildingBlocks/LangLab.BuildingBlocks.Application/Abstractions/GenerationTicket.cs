namespace LangLab.BuildingBlocks.Application.Abstractions;

/// <summary>Identifies one attempt to produce the result for a content digest.</summary>
public readonly record struct GenerationTicket(string Digest, Guid AttemptId)
{
    public static readonly TimeSpan InitialProbeDelay = TimeSpan.FromMilliseconds(40);
    public static readonly TimeSpan MaxProbeDelay = TimeSpan.FromMilliseconds(500);

    public void EnsureMatches(string expectedDigest)
    {
        if (AttemptId == Guid.Empty || !string.Equals(Digest, expectedDigest, StringComparison.Ordinal))
            throw new InvalidOperationException("The generated result does not match the pending attempt.");
    }

    public static TimeSpan NextProbeDelay(TimeSpan delay) =>
        TimeSpan.FromTicks(Math.Min(MaxProbeDelay.Ticks, delay.Ticks * 2));
}
