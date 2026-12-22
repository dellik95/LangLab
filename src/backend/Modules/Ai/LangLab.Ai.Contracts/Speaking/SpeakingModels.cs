namespace LangLab.Ai.Contracts;

public sealed record SpeakingPromptDto(
    string Id,
    string TargetLanguage,
    string LevelCode,
    string Category,
    string TargetText,
    string Translation,
    string PronunciationTip);

public sealed record PronunciationFeedbackItemDto(
    string Segment,
    string Comment,
    string? Suggestion = null);

public sealed record CreateSpeechAttemptRequest(
    string ExpectedText,
    string? PromptId = null,
    string TargetLanguage = "es",
    string InstructionLocale = "uk",
    string LevelCode = "A1",
    bool ConsentGranted = false,
    string? AudioBase64 = null,
    string? AudioContentType = null,
    string? SpokenTranscriptHint = null);

public sealed record SpeechAttemptSummaryDto(
    Guid Id,
    string TargetLanguage,
    string LevelCode,
    string ExpectedText,
    string Transcript,
    int? OverallScore,
    bool HasAudio,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ExpiresAtUtc);

public sealed record SpeechAttemptDto(
    Guid Id,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string PromptId,
    string ExpectedText,
    string Transcript,
    int? OverallScore,
    int? AccuracyScore,
    int? FluencyScore,
    string SummaryFeedback,
    IReadOnlyList<PronunciationFeedbackItemDto> FeedbackItems,
    bool HasAudio,
    string? AudioUrl,
    string Status,
    DateTimeOffset ConsentAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? AudioDeletedAtUtc,
    string PromptVersion,
    string Model,
    string TraceId);
