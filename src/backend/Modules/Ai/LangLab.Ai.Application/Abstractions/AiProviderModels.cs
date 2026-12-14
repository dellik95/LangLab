using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Abstractions;

public sealed record AgentRuntimeOverride(
    string? Model,
    string? SystemPromptTemplate,
    IReadOnlyList<string>? EnabledTools,
    float? Temperature,
    int? MaxOutputTokens);
public sealed record AiProviderRequest(
    string AgentKey,
    string Model,
    string SystemPrompt,
    string UserPrompt,
    string CorrelationId,
    string InstructionLocale,
    IReadOnlyList<string> EnabledTools,
    float Temperature,
    int MaxOutputTokens,
    bool RequireJsonObject,
    bool RequireNativeSchema = false);
public sealed record AiProviderResponse<TOutput>(
    TOutput? TypedOutput,
    string RawContent,
    int InputTokens,
    int OutputTokens,
    string ProviderName,
    string ModelName)
    where TOutput : notnull;
public enum AiProviderErrorKind
{
    TimedOut = 0,
    RateLimited = 1,
    Unavailable = 2,
    Cancelled = 3,
    Refused = 4,
    Truncated = 5,
    InvalidOutput = 6
}
public sealed record ModerationDecision(
    bool IsAllowed,
    string? Category,
    string? UserFriendlyMessage);
public sealed record BudgetReservationResult(
    BudgetReservationStatus Status,
    UsageReservation? Reservation,
    string? CachedResultJson,
    int RetryAfterSeconds = 60);
public enum BudgetReservationStatus
{
    Reserved = 0,
    IdempotentReplay = 1,
    InProgressDuplicate = 2,
    TokenQuotaExceeded = 3,
    SpendCapExceeded = 4,
    RequestConflict = 5,
    TerminalFailure = 6,
    ConcurrentUpdate = 7
}
