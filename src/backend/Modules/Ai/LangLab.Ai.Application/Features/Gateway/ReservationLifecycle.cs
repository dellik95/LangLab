using System.Diagnostics;
using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.Extensions.Logging;
using static LangLab.Ai.Application.Features.Gateway.ExecutionJournal;

namespace LangLab.Ai.Application.Features.Gateway;

internal sealed class ReservationLifecycle(IAiBudget budget, IClock clock, ILogger logger,
    IAiChatProvider provider, ExecutionJournal journal)
{
    public Task ReleaseAsync(Guid id, ReservationState state) =>
        budget.ReleaseReservationAsync(id, state, clock.UtcNow, CancellationToken.None);

    public async Task<bool> CommitAsync(Guid id, int tokens, decimal cost, string json)
    {
        try
        {
            return await budget.CommitReservationAsync(id, tokens, cost, json, clock.UtcNow, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning("Unconfirmed AI commit {ReservationId} ({ErrorType})", id, ex.GetType().Name);
            var receipt = await budget.ReadReservationAsync(id, CancellationToken.None);
            if (receipt?.State == ReservationState.Committed) return receipt.ResultJson == json;
            if (receipt?.State != ReservationState.Reserved) return false;
            return await budget.CommitReservationAsync(id, tokens, cost, json, clock.UtcNow, CancellationToken.None);
        }
    }

    internal async Task<Outcome<AgentRunResult<TOutput>>?> ResolveReservationAsync<TOutput>(
        BudgetReservationResult reservationResult, AgentVersion agent, AgentRunRequest request, RenderedPrompt renderedPrompt,
        Func<TOutput, bool> schemaValidator, string effectiveModel, string traceId, DateTimeOffset nowUtc,
        Stopwatch stopwatch, CancellationToken cancellationToken) where TOutput : notnull
    {
        switch (reservationResult.Status)
        {
            case BudgetReservationStatus.IdempotentReplay:
                {
                    TOutput? cached = default;
                    try
                    {
                        if (reservationResult.CachedResultJson is { } json)
                            cached = JsonSerializer.Deserialize<TOutput>(json, AgentOutputValidator.JsonOptions);
                    }
                    catch (JsonException)
                    {
                        return (DomainFailure)new ConflictFailure(AiErrorCodes.InvalidCachedResult, "Stored response cannot be replayed.");
                    }

                    if (cached is not null && schemaValidator(cached))
                    {
                        RecordMetric(agent.AgentKey, agent.Model, provider.ProviderName, "idempotent_replay", stopwatch.Elapsed.TotalMilliseconds, 0);
                        return new AgentRunResult<TOutput>(
                            cached,
                            effectiveModel,
                            provider.ProviderName,
                            agent.PromptVersion,
                            renderedPrompt.LanguageOverrideKey,
                            0,
                            0,
                            0m,
                            reservationResult.Reservation?.TraceId ?? traceId,
                            FromIdempotentCache: true);
                    }
                    return (DomainFailure)new ConflictFailure(AiErrorCodes.InvalidCachedResult, "Stored response cannot be replayed.");
                }

            case BudgetReservationStatus.RequestConflict:
                return (DomainFailure)new ConflictFailure(AiErrorCodes.RequestConflict, "This request id has different inputs.");
            case BudgetReservationStatus.TerminalFailure:
                return (DomainFailure)new ConflictFailure(AiErrorCodes.RequestClosed, "This attempt ended. Start a new attempt with a new request id.");
            case BudgetReservationStatus.ConcurrentUpdate:
                return (DomainFailure)new ConflictFailure(AiErrorCodes.ConcurrentQuotaUpdate, "Quota changed. Retry with the same request id.");
            case BudgetReservationStatus.InProgressDuplicate:
                return new DomainFailure(new ConflictFailure(
                    AiErrorCodes.RequestInProgress,
                    "A request with this requestId is already being processed."));

            case BudgetReservationStatus.TokenQuotaExceeded:
                await journal.LogExecutionAsync(
                    request, agent, renderedPrompt.Parameters, 0, 0, 0m,
                    (int)stopwatch.ElapsedMilliseconds, AiExecutionStatus.RateLimited,
                    AiErrorCodes.QuotaExceeded, traceId, nowUtc, cancellationToken);
                RecordMetric(agent.AgentKey, agent.Model, provider.ProviderName, "quota_exceeded", stopwatch.Elapsed.TotalMilliseconds, 0);
                return new DomainFailure(new TooManyRequestsFailure(
                    AiErrorCodes.QuotaExceeded,
                    renderedPrompt.Parameters.InstructionLocale == "uk"
                        ? "Вичерпано місячну квоту AI-токенів. Спробуйте пізніше."
                        : "Monthly AI token quota exceeded. Please try again later.",
                    reservationResult.RetryAfterSeconds));

            case BudgetReservationStatus.SpendCapExceeded:
                await journal.LogExecutionAsync(
                    request, agent, renderedPrompt.Parameters, 0, 0, 0m,
                    (int)stopwatch.ElapsedMilliseconds, AiExecutionStatus.RateLimited,
                    AiErrorCodes.MonthlySpendCapExceeded, traceId, nowUtc, cancellationToken);
                RecordMetric(agent.AgentKey, agent.Model, provider.ProviderName, "spend_cap_exceeded", stopwatch.Elapsed.TotalMilliseconds, 0);
                return new DomainFailure(new TooManyRequestsFailure(
                    AiErrorCodes.MonthlySpendCapExceeded,
                    renderedPrompt.Parameters.InstructionLocale == "uk"
                        ? "Досягнуто місячного ліміту витрат AI. Спробуйте у наступному періоді."
                        : "Monthly AI spend cap reached. Please try again in the next period.",
                    reservationResult.RetryAfterSeconds));
        }

        return null;
    }
}
