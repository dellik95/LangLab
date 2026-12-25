namespace LangLab.Ai.Application.Features.Writing;

public sealed record RawWritingAnnotation(
    int Start,
    int Length,
    string? OriginalText,
    string Category,
    string Replacement,
    string Explanation);

public sealed record WritingCoachAgentOutput(
    string CorrectedText,
    int OverallScore,
    int GrammarScore,
    int VocabularyScore,
    int CoherenceScore,
    int StyleScore,
    string SummaryFeedback,
    IReadOnlyList<RawWritingAnnotation> Annotations);
