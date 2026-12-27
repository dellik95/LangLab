using System.ComponentModel;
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
    [property: Description("Word or short phrase from the source/translated sentence.")]
    string Term,
    [property: Description("Meaning written strictly in the learner's instructionLocale.")]
    string Meaning,
    [property: Description("Concise grammar note written strictly in the learner's instructionLocale.")]
    string GrammarNote);

public sealed record AiRelatedExpression(
    [property: Description("Useful related expression in the targetLanguage.")]
    string Expression,
    [property: Description("Translation of the expression in the learner's instructionLocale.")]
    string Translation,
    [property: Description("Short usage hint in the learner's instructionLocale.")]
    string? UsageHint);

public sealed record AiTranslationAgentOutput(
    [property: Description("Natural translation of the learner's text in the requested output language.")]
    string Translation,
    [property: Description("1-3 clear sentences explaining key structures, written strictly in instructionLocale.")]
    string Explanation,
    [property: Description("Key grammar or vocabulary breakdown items.")]
    IReadOnlyList<AiTranslationBreakdownItem>? GrammarBreakdown,
    [property: Description("Related natural expressions in targetLanguage with translations in instructionLocale.")]
    IReadOnlyList<AiRelatedExpression>? RelatedExpressions,
    [property: Description("Register, nuance, or common pitfall note written strictly in instructionLocale.")]
    string? UsageNote,
    [property: Description("Natural example sentences in targetLanguage with brief gloss in instructionLocale.")]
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
