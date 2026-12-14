using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence;

/// <summary>Only the digest and attempt metadata are persisted, never the input text.</summary>
public sealed class PendingGeneration
{
    private PendingGeneration() { }
    public string Digest { get; private set; } = null!;
    public Guid AttemptId { get; private set; }
    public DateTimeOffset ExpiresAtUtc { get; private set; }

    internal static PendingGeneration From(GenerationTicket ticket, DateTimeOffset expiresAt = default) =>
        new() { Digest = ticket.Digest, AttemptId = ticket.AttemptId, ExpiresAtUtc = expiresAt };

    internal void Restart(Guid attemptId, DateTimeOffset expiresAt)
    {
        AttemptId = attemptId;
        ExpiresAtUtc = expiresAt;
    }
}
