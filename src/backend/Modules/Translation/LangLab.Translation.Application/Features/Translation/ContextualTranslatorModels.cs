using LangLab.Translation.Contracts;

namespace LangLab.Translation.Application.Features.Translation;

public sealed record TranslationOutput(
    string Translation,
    string Explanation,
    IReadOnlyList<TranslationBreakdownItemDto>? GrammarBreakdown,
    IReadOnlyList<RelatedExpressionDto>? RelatedExpressions,
    string? UsageNote,
    IReadOnlyList<string>? Examples);

public sealed record TranslationProviderResult(
    TranslationOutput Output,
    string Provider,
    string Model,
    string PromptVersion,
    string TraceId,
    decimal CostUsd);
