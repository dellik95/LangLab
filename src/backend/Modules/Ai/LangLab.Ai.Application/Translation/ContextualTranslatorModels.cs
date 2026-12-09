using LangLab.Ai.Contracts;

namespace LangLab.Ai.Application.Translation;

public sealed record TranslationAgentOutput(
    string Translation,
    string Explanation,
    IReadOnlyList<TranslationBreakdownItemDto>? GrammarBreakdown,
    IReadOnlyList<RelatedExpressionDto>? RelatedExpressions,
    string? UsageNote,
    IReadOnlyList<string>? Examples);
