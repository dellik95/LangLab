using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Contracts;

public sealed record AiTranslationAgentInput(
    Guid UserId,
    string RequestId,
    string CorrelationId,
    string SourceLanguage,
    string TargetLanguage,
    string TargetVariant,
    string InstructionLocale,
    string LevelScale,
    string LevelCode,
    string Text,
    string? Context,
    bool ContextualOnly);

public sealed record AiTranslationBreakdownItem(
    string Term,
    string Meaning,
    string GrammarNote);

public sealed record AiRelatedExpression(
    string Expression,
    string Translation,
    string? UsageHint);

public sealed record AiTranslationAgentOutput(
    string Translation,
    string Explanation,
    IReadOnlyList<AiTranslationBreakdownItem>? GrammarBreakdown,
    IReadOnlyList<AiRelatedExpression>? RelatedExpressions,
    string? UsageNote,
    IReadOnlyList<string>? Examples);

public sealed record AiTranslationAgentResult(
    AiTranslationAgentOutput Output,
    string Provider,
    string Model,
    string PromptVersion,
    string TraceId,
    decimal CostUsd);

public interface IAiTranslatorAgent
{
    bool IsConfigured { get; }
    Task<Outcome<string>> GetConfigFingerprintAsync(CancellationToken cancellationToken = default);
    Task<Outcome<AiTranslationAgentResult>> TranslateAsync(
        AiTranslationAgentInput input,
        CancellationToken cancellationToken = default);
}
