using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Domain.Entities;

/// <summary>
/// Persisted roleplay session anchored to a versioned scenario and backing AiConversation (#88 [AI1]).
/// </summary>
public sealed class RoleplaySession
{
    public Guid Id { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public string ScenarioId { get; private set; } = string.Empty;
    public int ScenarioVersion { get; private set; }
    public Guid ConversationId { get; private set; }
    public string TargetLanguage { get; private set; } = "es";
    public string InstructionLocale { get; private set; } = "uk";
    public string LevelCode { get; private set; } = "A2";
    public RoleplaySessionStatus Status { get; private set; }
    public string CompletedMissionsJson { get; private set; } = "[]";
    public string? SummaryJson { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public DateTimeOffset? FinishedAtUtc { get; private set; }

    private RoleplaySession() { }

    public static RoleplaySession Start(
        Guid ownerUserId,
        string scenarioId,
        int scenarioVersion,
        Guid conversationId,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        DateTimeOffset nowUtc) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            OwnerUserId = ownerUserId,
            ScenarioId = scenarioId.Trim(),
            ScenarioVersion = scenarioVersion,
            ConversationId = conversationId,
            TargetLanguage = targetLanguage.Trim().ToLowerInvariant(),
            InstructionLocale = instructionLocale.Trim().ToLowerInvariant(),
            LevelCode = levelCode.Trim().ToUpperInvariant(),
            Status = RoleplaySessionStatus.Active,
            CompletedMissionsJson = "[]",
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

    public void UpdateCompletedMissions(string completedMissionsJson, DateTimeOffset nowUtc)
    {
        CompletedMissionsJson = string.IsNullOrWhiteSpace(completedMissionsJson) ? "[]" : completedMissionsJson;
        UpdatedAtUtc = nowUtc;
    }

    public void Complete(string completedMissionsJson, string summaryJson, DateTimeOffset nowUtc)
    {
        CompletedMissionsJson = string.IsNullOrWhiteSpace(completedMissionsJson) ? "[]" : completedMissionsJson;
        SummaryJson = summaryJson;
        Status = RoleplaySessionStatus.Completed;
        FinishedAtUtc ??= nowUtc;
        UpdatedAtUtc = nowUtc;
    }
}

/// <summary>
/// Persisted versioned writing evaluation with validated UTF-16 span annotations (#89 [AI2]).
/// </summary>
public sealed class WritingReview
{
    public Guid Id { get; private set; }
    public Guid OwnerUserId { get; private set; }
    public string TargetLanguage { get; private set; } = "es";
    public string InstructionLocale { get; private set; } = "uk";
    public string LevelCode { get; private set; } = "A2";
    public string WritingType { get; private set; } = "essay";
    public string SourceText { get; private set; } = string.Empty;
    public int SourceVersion { get; private set; } = 1;
    public string CorrectedText { get; private set; } = string.Empty;
    public int OverallScore { get; private set; }
    public int GrammarScore { get; private set; }
    public int VocabularyScore { get; private set; }
    public int CoherenceScore { get; private set; }
    public int StyleScore { get; private set; }
    public string SummaryFeedback { get; private set; } = string.Empty;
    public string AnnotationsJson { get; private set; } = "[]";
    public string PromptVersion { get; private set; } = string.Empty;
    public string Model { get; private set; } = string.Empty;
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private WritingReview() { }

    public static WritingReview Create(
        Guid ownerUserId,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        string writingType,
        string sourceText,
        int sourceVersion,
        string correctedText,
        int overallScore,
        int grammarScore,
        int vocabularyScore,
        int coherenceScore,
        int styleScore,
        string summaryFeedback,
        string annotationsJson,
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
            WritingType = writingType.Trim().ToLowerInvariant(),
            SourceText = sourceText,
            SourceVersion = Math.Max(1, sourceVersion),
            CorrectedText = correctedText,
            OverallScore = Math.Clamp(overallScore, 0, 100),
            GrammarScore = Math.Clamp(grammarScore, 0, 100),
            VocabularyScore = Math.Clamp(vocabularyScore, 0, 100),
            CoherenceScore = Math.Clamp(coherenceScore, 0, 100),
            StyleScore = Math.Clamp(styleScore, 0, 100),
            SummaryFeedback = summaryFeedback,
            AnnotationsJson = string.IsNullOrWhiteSpace(annotationsJson) ? "[]" : annotationsJson,
            PromptVersion = promptVersion,
            Model = model,
            TraceId = traceId,
            CreatedAtUtc = nowUtc
        };
}
