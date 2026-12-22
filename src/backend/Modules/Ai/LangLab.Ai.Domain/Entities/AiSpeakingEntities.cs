using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Domain.Entities;

/// <summary>
/// Persisted learner speaking & pronunciation attempt with explicit GDPR voice consent
/// and mandatory 30-day automatic audio retention (#90 [AI3], #117).
/// </summary>
public sealed class SpeechAttempt
{
    public Guid Id { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public string TargetLanguage { get; private set; } = "es";
    public string InstructionLocale { get; private set; } = "uk";
    public string LevelCode { get; private set; } = "A1";
    public string PromptId { get; private set; } = string.Empty;
    public string ExpectedText { get; private set; } = string.Empty;
    public string? AudioContentType { get; private set; }
    public byte[]? AudioData { get; private set; }
    public int AudioByteSize { get; private set; }
    public DateTimeOffset ConsentAtUtc { get; private set; }
    public string Transcript { get; private set; } = string.Empty;
    public int OverallScore { get; private set; }
    public int AccuracyScore { get; private set; }
    public bool HasSpeechAnalysis { get; private set; }
    public int? FluencyScore { get; private set; }
    public string SummaryFeedback { get; private set; } = string.Empty;
    public string FeedbackJson { get; private set; } = "[]";
    public SpeechAttemptStatus Status { get; private set; }
    public string PromptVersion { get; private set; } = string.Empty;
    public string Model { get; private set; } = string.Empty;
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? AudioDeletedAtUtc { get; private set; }

    private SpeechAttempt() { }

    public static SpeechAttempt Create(
        Guid ownerUserId,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        string promptId,
        string expectedText,
        string? audioContentType,
        byte[]? audioData,
        DateTimeOffset consentAtUtc,
        string transcript,
        int overallScore,
        int accuracyScore,
        int? fluencyScore,
        string summaryFeedback,
        string feedbackJson,
        string promptVersion,
        string model,
        string traceId,
        DateTimeOffset nowUtc) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            OwnerUserId = ownerUserId,
            TargetLanguage = targetLanguage.Trim().ToLowerInvariant(),
            InstructionLocale = instructionLocale.Trim().ToLowerInvariant(),
            LevelCode = levelCode.Trim().ToUpperInvariant(),
            PromptId = promptId.Trim(),
            ExpectedText = expectedText.Trim(),
            AudioContentType = audioData is { Length: > 0 } ? audioContentType?.Trim() : null,
            AudioData = audioData is { Length: > 0 } ? audioData : null,
            AudioByteSize = audioData?.Length ?? 0,
            ConsentAtUtc = consentAtUtc,
            Transcript = transcript.Trim(),
            OverallScore = Math.Clamp(overallScore, 0, 100),
            AccuracyScore = Math.Clamp(accuracyScore, 0, 100),
            HasSpeechAnalysis = audioData is { Length: > 0 },
            FluencyScore = fluencyScore.HasValue ? Math.Clamp(fluencyScore.Value, 0, 100) : null,
            SummaryFeedback = summaryFeedback.Trim(),
            FeedbackJson = string.IsNullOrWhiteSpace(feedbackJson) ? "[]" : feedbackJson,
            Status = audioData is { Length: > 0 } ? SpeechAttemptStatus.Completed : SpeechAttemptStatus.AudioDeleted,
            PromptVersion = promptVersion,
            Model = model,
            TraceId = traceId,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = nowUtc.AddDays(AiLimits.SpeechRetentionDays)
        };

    public bool HasActiveAudio(DateTimeOffset nowUtc) =>
        AudioData is { Length: > 0 } && AudioDeletedAtUtc is null && ExpiresAtUtc > nowUtc;

    public void DeleteAudio(DateTimeOffset nowUtc)
    {
        AudioData = null;
        AudioContentType = null;
        AudioByteSize = 0;
        AudioDeletedAtUtc ??= nowUtc;
        Status = SpeechAttemptStatus.AudioDeleted;
    }
}
