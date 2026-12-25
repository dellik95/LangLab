using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Common.Abstractions;

public interface IAiBudget
{
    Task<UsageReservation?> ReadReservationAsync(Guid id, CancellationToken ct);
    Task<AiQuota?> ReadQuotaAsync(Guid userId, string agentKey, string periodKey, CancellationToken ct);

    Task<BudgetReservationResult> TryReserveBudgetAsync(
        Guid userId,
        string requestId,
        string requestHash,
        string agentKey,
        string periodKey,
        int estimatedTokens,
        decimal estimatedCostUsd,
        int monthlyTokenLimit,
        decimal defaultSpendCapUsd,
        string traceId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task<bool> CommitReservationAsync(
        Guid reservationId,
        int actualTokens,
        decimal actualCostUsd,
        string serializedResultJson,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task ReleaseReservationAsync(
        Guid reservationId,
        ReservationState terminalState,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);
}
