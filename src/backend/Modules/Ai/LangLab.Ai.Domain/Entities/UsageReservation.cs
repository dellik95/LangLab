using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

public sealed class UsageReservation : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string RequestId { get; private set; } = string.Empty;
    public string AgentKey { get; private set; } = string.Empty;
    public string Bucket { get; private set; } = string.Empty;
    public int ReservedTokens { get; private set; }
    public ReservationState State { get; private set; }
    public string? ResultJson { get; private set; }
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    private UsageReservation() { }

    public static UsageReservation Create(
        Guid userId,
        string requestId,
        string agentKey,
        string bucket,
        int reservedTokens,
        string traceId,
        DateTimeOffset nowUtc)
    {
        return new UsageReservation
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RequestId = requestId.Trim(),
            AgentKey = agentKey.Trim().ToLowerInvariant(),
            Bucket = bucket.Trim(),
            ReservedTokens = Math.Max(0, reservedTokens),
            State = ReservationState.Reserved,
            TraceId = traceId.Trim(),
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };
    }

    public void MarkCommitted(string resultJson, DateTimeOffset nowUtc)
    {
        State = ReservationState.Committed;
        ResultJson = resultJson;
        UpdatedAtUtc = nowUtc;
    }

    public void MarkReleased(DateTimeOffset nowUtc)
    {
        State = ReservationState.Released;
        UpdatedAtUtc = nowUtc;
    }

    public void MarkFailed(DateTimeOffset nowUtc)
    {
        State = ReservationState.Failed;
        UpdatedAtUtc = nowUtc;
    }
}
