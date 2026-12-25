namespace LangLab.Translation.Contracts;

public static class TranslationOperations
{
    public const string Plain = "plain";
    public const string Contextual = "contextual";
    public const string Explain = "explain";
    public const string AdminProbe = "admin_probe";
}

public static class TranslationQualityStatuses
{
    public const string Verified = "verified";
    public const string Uncertain = "uncertain";
    public const string Rejected = "rejected";
}

// Only Content supplies this scope after reading the published lesson.
public sealed record LessonTranslationScope(Guid LessonId, int Version, Guid? RevisionId);

public sealed record TranslateTextRequest(
    string SourceLanguage,
    string TargetLanguage,
    string Text,
    string? LevelCode = null,
    string? Context = null,
    string? InstructionLocale = null,
    string? RequestId = null,
    string Operation = TranslationOperations.Plain)
{
    public static bool IsValidBatch(IReadOnlyList<TranslateTextRequest> requests) =>
        requests.Count is >= 1 and <= 50 && requests.All(item => item is not null);
}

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
    DateTimeOffset CreatedAtUtc,
    string Provider,
    string Operation = TranslationOperations.Plain,
    bool IsFallback = false,
    string QualityStatus = TranslationQualityStatuses.Verified,
    string? ExplanationUnavailableReason = null);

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
    DateTimeOffset CreatedAtUtc,
    string Provider,
    string Model,
    string PromptVersion);

public sealed record TranslationBatchItem(TranslationResultDto? Result, string? ErrorCode);
