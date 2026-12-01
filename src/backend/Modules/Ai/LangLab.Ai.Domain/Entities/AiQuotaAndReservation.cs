using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

public sealed class AiQuota : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public string AgentKey { get; private set; } = string.Empty;
    public string PeriodKey { get; private set; } = string.Empty;
    public int MonthlyTokenLimit { get; private set; }
    public int UsedTokens { get; private set; }
    public int ReservedTokens { get; private set; }
    public decimal MonthlySpendCapUsd { get; private set; }
    public decimal SpentUsd { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public int RemainingTokens => Math.Max(0, MonthlyTokenLimit - UsedTokens - ReservedTokens);
    public decimal RemainingSpendUsd => Math.Max(0m, MonthlySpendCapUsd - SpentUsd);

    private AiQuota() { }

    public static AiQuota Create(
        Guid userId,
        string agentKey,
        string periodKey,
        int monthlyTokenLimit,
        decimal monthlySpendCapUsd,
        DateTimeOffset nowUtc)
    {
        return new AiQuota
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            AgentKey = agentKey.Trim().ToLowerInvariant(),
            PeriodKey = periodKey.Trim(),
            MonthlyTokenLimit = Math.Max(0, monthlyTokenLimit),
            UsedTokens = 0,
            ReservedTokens = 0,
            MonthlySpendCapUsd = Math.Max(0m, monthlySpendCapUsd),
            SpentUsd = 0m,
            UpdatedAtUtc = nowUtc
        };
    }

    public bool CanReserve(int requestedTokens, decimal estimatedCostUsd) =>
        UsedTokens + ReservedTokens + requestedTokens <= MonthlyTokenLimit
        && SpentUsd + estimatedCostUsd <= MonthlySpendCapUsd;

    public bool IsSpendCapReached(decimal estimatedCostUsd) =>
        SpentUsd + estimatedCostUsd > MonthlySpendCapUsd;

    public void Reserve(int tokens, DateTimeOffset nowUtc)
    {
        ReservedTokens += Math.Max(0, tokens);
        UpdatedAtUtc = nowUtc;
    }

    public void Commit(int reservedTokens, int actualTokens, decimal actualCostUsd, DateTimeOffset nowUtc)
    {
        ReservedTokens = Math.Max(0, ReservedTokens - Math.Max(0, reservedTokens));
        UsedTokens += Math.Max(0, actualTokens);
        SpentUsd = Math.Round(SpentUsd + Math.Max(0m, actualCostUsd), 6, MidpointRounding.AwayFromZero);
        UpdatedAtUtc = nowUtc;
    }

    public void Release(int reservedTokens, DateTimeOffset nowUtc)
    {
        ReservedTokens = Math.Max(0, ReservedTokens - Math.Max(0, reservedTokens));
        UpdatedAtUtc = nowUtc;
    }
}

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
