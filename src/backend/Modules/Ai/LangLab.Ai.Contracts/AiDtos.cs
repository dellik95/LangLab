namespace LangLab.Ai.Contracts;

public sealed record TranslateTextRequest(
    string SourceLanguage,
    string TargetLanguage,
    string Text,
    string? LevelCode = null,
    string? Context = null,
    string? InstructionLocale = null,
    string? RequestId = null);

public sealed record TranslationBreakdownItemDto(
    string Term,
    string Meaning,
    string GrammarNote);

public sealed record RelatedExpressionDto(
    string Expression,
    string Translation,
    string? UsageHint);

public sealed record TranslationResultDto(
    Guid EntryId,
    string RequestId,
    string SourceLanguage,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string SourceText,
    string Translation,
    string Explanation,
    IReadOnlyList<TranslationBreakdownItemDto> GrammarBreakdown,
    IReadOnlyList<RelatedExpressionDto> RelatedExpressions,
    string UsageNote,
    IReadOnlyList<string> Examples,
    string PromptVersion,
    string Model,
    string TraceId,
    bool FromIdempotentCache,
    DateTimeOffset CreatedAtUtc);

public sealed record TranslationHistoryItemDto(
    Guid Id,
    string SourceLanguage,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string SourceText,
    string TranslatedText,
    string Explanation,
    IReadOnlyList<TranslationBreakdownItemDto> GrammarBreakdown,
    IReadOnlyList<RelatedExpressionDto> RelatedExpressions,
    string UsageNote,
    IReadOnlyList<string> Examples,
    string TraceId,
    DateTimeOffset CreatedAtUtc);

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
    bool EuDataResidencyEnforced);
