using LangLab.Ai.Domain.Constants;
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
    public decimal ReservedUsd { get; private set; }
    public decimal SpentUsd { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public int RemainingTokens => RemainingFor(MonthlyTokenLimit);
    public decimal RemainingSpendUsd => Math.Max(0m, MonthlySpendCapUsd - SpentUsd - ReservedUsd);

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

    public int RemainingFor(int limit) => (int)Math.Max(0L, (long)limit - UsedTokens - ReservedTokens);

    public bool CanReserve(int requestedTokens, decimal estimatedCostUsd, int limit) =>
        limit > 0 && requestedTokens >= 0 && requestedTokens <= RemainingFor(limit)
        && estimatedCostUsd >= 0m && !IsSpendCapReached(estimatedCostUsd);

    public bool IsSpendCapReached(decimal estimatedCostUsd) =>
        estimatedCostUsd > 0 && SpentUsd + ReservedUsd + estimatedCostUsd > MonthlySpendCapUsd;

    public void Reserve(int tokens, decimal estimatedCostUsd, DateTimeOffset nowUtc, int limit)
    {
        if (!CanReserve(tokens, estimatedCostUsd, limit)) throw new InvalidOperationException("Insufficient quota.");
        MonthlyTokenLimit = limit;
        ReservedTokens += tokens;
        ReservedUsd += estimatedCostUsd;
        UpdatedAtUtc = nowUtc;
    }

    public void Commit(int reservedTokens, decimal reservedUsd, int actualTokens, decimal actualCostUsd, DateTimeOffset nowUtc)
    {
        Release(reservedTokens, reservedUsd, nowUtc);
        UsedTokens += Math.Max(0, actualTokens);
        SpentUsd = Math.Round(SpentUsd + Math.Max(0m, actualCostUsd), AiLimits.CostDecimalPlaces, MidpointRounding.AwayFromZero);
        UpdatedAtUtc = nowUtc;
    }

    public void ReconcileOutstanding(int tokens, decimal dollars, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tokens);
        ArgumentOutOfRangeException.ThrowIfNegative(dollars);
        ReservedTokens = tokens;
        ReservedUsd = dollars;
        UpdatedAtUtc = now;
    }

    public void Release(int reservedTokens, decimal reservedUsd, DateTimeOffset nowUtc)
    {
        if (reservedTokens > ReservedTokens || reservedUsd > ReservedUsd || reservedUsd < 0 || reservedTokens < 0)
            throw new InvalidOperationException("Reservation does not match the outstanding budget.");
        ReservedTokens -= reservedTokens;
        ReservedUsd -= reservedUsd;
        UpdatedAtUtc = nowUtc;
    }
}
