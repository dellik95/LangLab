using System.ComponentModel;

namespace LangLab.Ai.Application.Features.Writing;

public sealed record RawWritingAnnotation(
    [property: Description("Exact 0-based UTF-16 start offset in the learner's text.")]
    int Start,
    [property: Description("Exact UTF-16 length of the annotated span in the learner's text.")]
    int Length,
    [property: Description("Exact substring from the learner's text at [Start..Start+Length].")]
    string? OriginalText,
    [property: Description("One of: grammar, spelling, vocabulary, style.")]
    string Category,
    [property: Description("Corrected replacement text in targetLanguage.")]
    string Replacement,
    [property: Description("Explanation written strictly in instructionLocale.")]
    string Explanation);

public sealed record WritingCoachAgentOutput(
    [property: Description("Polished natural corrected version of the learner's text in targetLanguage.")]
    string CorrectedText,
    [property: Description("Overall writing score (0..100).")]
    int OverallScore,
    [property: Description("Grammar score (0..100).")]
    int GrammarScore,
    [property: Description("Vocabulary score (0..100).")]
    int VocabularyScore,
    [property: Description("Coherence score (0..100).")]
    int CoherenceScore,
    [property: Description("Style score (0..100).")]
    int StyleScore,
    [property: Description("Encouraging structured summary feedback written strictly in instructionLocale.")]
    string SummaryFeedback,
    [property: Description("Exact inline span annotations for errors or improvements.")]
    IReadOnlyList<RawWritingAnnotation> Annotations);
