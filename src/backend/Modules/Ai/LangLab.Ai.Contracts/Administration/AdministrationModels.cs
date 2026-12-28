namespace LangLab.Ai.Contracts;

public sealed record SubmitAiReportRequest(
    string AgentKey,
    string TraceId,
    string Reason,
    string? Snippet = null);

public sealed record AiReportDto(
    Guid Id,
    string AgentKey,
    string TraceId,
    string Reason,
    string Status,
    DateTimeOffset CreatedAtUtc);

public sealed record AiQuotaSummaryDto(
    string AgentKey,
    string PeriodKey,
    int MonthlyTokenLimit,
    int UsedTokens,
    int ReservedTokens,
    int RemainingTokens,
    decimal MonthlySpendCapUsd,
    decimal SpentUsd,
    string Provider,
    string Region,
    bool EuDataResidencyEnforced,
    int MonthlyTranslationCharacterLimit = 0,
    long UsedTranslationCharacters = 0,
    long RemainingTranslationCharacters = 0,
    DateTimeOffset? TranslationResetsAtUtc = null,
    bool IsAvailable = true);
