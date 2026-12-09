namespace LangLab.Ai.Contracts;

public sealed record WritingAnnotationDto(
    int Start,
    int Length,
    string OriginalText,
    string Category,
    string Replacement,
    string Explanation);

public sealed record CreateWritingReviewRequest(
    string SourceText,
    string TargetLanguage = "es",
    string InstructionLocale = "uk",
    string LevelCode = "A2",
    string WritingType = "essay",
    int SourceVersion = 1,
    string? RequestId = null);

public sealed record WritingReviewSummaryDto(
    Guid Id,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string WritingType,
    int SourceVersion,
    string TextPreview,
    int OverallScore,
    int AnnotationCount,
    DateTimeOffset CreatedAtUtc);

public sealed record WritingReviewDto(
    Guid Id,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string WritingType,
    string SourceText,
    int SourceVersion,
    string CorrectedText,
    int OverallScore,
    int GrammarScore,
    int VocabularyScore,
    int CoherenceScore,
    int StyleScore,
    string SummaryFeedback,
    IReadOnlyList<WritingAnnotationDto> Annotations,
    string PromptVersion,
    string Model,
    string TraceId,
    DateTimeOffset CreatedAtUtc);
