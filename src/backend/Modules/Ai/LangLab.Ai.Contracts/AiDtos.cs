using System.Text.Json;

namespace LangLab.Ai.Contracts;

public sealed record TranslateTextRequest(
    string SourceLanguage,
    string TargetLanguage,
    string Text,
    string? LevelCode = null,
    string? Context = null,
    string? InstructionLocale = null,
    string? RequestId = null)
{
    public static bool IsValidBatch(IReadOnlyList<TranslateTextRequest> requests) =>
        requests.Count is >= 1 and <= 50 && requests.All(item => item is not null);
}

public sealed record TranslationBreakdownItemDto(
    string Term,
    string Meaning,
    string GrammarNote);

public sealed record RelatedExpressionDto(
    string Expression,
    string Translation,
    string? UsageHint);

public sealed record TranslationResultDto(
    Guid EntryId,
    string RequestId,
    string SourceLanguage,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string SourceText,
    string Translation,
    string Explanation,
    IReadOnlyList<TranslationBreakdownItemDto> GrammarBreakdown,
    IReadOnlyList<RelatedExpressionDto> RelatedExpressions,
    string UsageNote,
    IReadOnlyList<string> Examples,
    string PromptVersion,
    string Model,
    string TraceId,
    bool FromIdempotentCache,
    DateTimeOffset CreatedAtUtc,
    string Provider);

public sealed record TranslationHistoryItemDto(
    Guid Id,
    string SourceLanguage,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string SourceText,
    string TranslatedText,
    string Explanation,
    IReadOnlyList<TranslationBreakdownItemDto> GrammarBreakdown,
    IReadOnlyList<RelatedExpressionDto> RelatedExpressions,
    string UsageNote,
    IReadOnlyList<string> Examples,
    string TraceId,
    DateTimeOffset CreatedAtUtc,
    string Provider,
    string Model,
    string PromptVersion);

public sealed record SubmitAiReportRequest(
    string AgentKey,
    string TraceId,
    string Reason,
    string? Snippet = null);

public sealed record AiReportDto(
    Guid Id,
    string AgentKey,
    string TraceId,
    string Reason,
    string Status,
    DateTimeOffset CreatedAtUtc);

public sealed record AiQuotaSummaryDto(
    string AgentKey,
    string PeriodKey,
    int MonthlyTokenLimit,
    int UsedTokens,
    int ReservedTokens,
    int RemainingTokens,
    decimal MonthlySpendCapUsd,
    decimal SpentUsd,
    string Provider,
    string Region,
    bool EuDataResidencyEnforced);

// --- AI Tutor DTOs (#40 [A03]) ---

public sealed record CreateAiConversationRequest(
    string? TargetLanguage = null,
    string? InstructionLocale = null,
    string? LevelCode = null,
    string? Mode = null,
    string? Title = null);

public sealed record AiConversationSummaryDto(
    Guid Id,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string Mode,
    string Title,
    string? LastMessagePreview,
    int MessageCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record SendTutorMessageRequest(
    string Content,
    string ClientMessageId);

public sealed record TutorCorrectionDto(
    string Original,
    string Corrected,
    string Reason);

public sealed record TutorVocabItemDto(
    string Term,
    string Translation,
    string? Example);

public sealed record AiMessageDto(
    Guid Id,
    Guid ConversationId,
    string Role,
    int Sequence,
    string Content,
    string State,
    string? ClientMessageId,
    string? Explanation,
    IReadOnlyList<TutorCorrectionDto> Corrections,
    IReadOnlyList<string> Tips,
    IReadOnlyList<TutorVocabItemDto> UsefulVocabulary,
    IReadOnlyList<string> FollowUpPrompts,
    string? PromptVersion,
    string? Model,
    string? TraceId,
    string? ErrorCode,
    DateTimeOffset CreatedAtUtc);

public sealed record AiConversationDetailDto(
    AiConversationSummaryDto Conversation,
    IReadOnlyList<AiMessageDto> Messages);

public sealed record SendTutorMessageResponse(
    AiConversationSummaryDto Conversation,
    AiMessageDto UserMessage,
    AiMessageDto AssistantMessage,
    bool FromIdempotentCache);

// --- Personal Exercise Generator DTOs (#41 [A04]) ---

public sealed record GenerateExerciseSetRequest(
    string Topic,
    string? TargetLanguage = null,
    string? InstructionLocale = null,
    string? LevelCode = null,
    string? ExerciseType = null,
    int Count = 5,
    string? RequestId = null);

/// <summary>
/// Student-safe preview of a generated exercise. NEVER includes AnswerKeyJson or canonical answers!
/// </summary>
public sealed record GeneratedExercisePreviewDto(
    Guid Id,
    int Position,
    string ExerciseType,
    string Difficulty,
    string AccentPolicy,
    string Topic,
    string Prompt,
    bool HasHint,
    JsonElement Payload,
    string AiAuthorAttribution,
    string ReviewStatus);

public sealed record ExerciseSetSummaryDto(
    Guid Id,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string Topic,
    string ExerciseType,
    int RequestedCount,
    int ValidatedCount,
    string Status,
    Guid? StartedSessionId,
    string? PromptVersion,
    string? Model,
    string? TraceId,
    DateTimeOffset CreatedAtUtc);

public sealed record ExerciseSetDetailDto(
    ExerciseSetSummaryDto Job,
    IReadOnlyList<GeneratedExercisePreviewDto> Exercises);

public sealed record StartExerciseSetRequest(
    string? StartRequestKey = null);

public sealed record StartExerciseSetResponse(
    Guid JobId,
    Guid SessionId,
    int ItemCount,
    bool ReusedExistingSession);

// --- AI Roleplay (#88 [AI1]) ---

public sealed record RoleplayMissionDto(
    string Id,
    string Label,
    bool Completed = false);

public sealed record RoleplayScenarioDto(
    string Id,
    int Version,
    string TargetLanguage,
    string LevelCode,
    string Title,
    string Description,
    string StudentRole,
    string AgentRole,
    string Goal,
    string OpeningLine,
    IReadOnlyList<RoleplayMissionDto> Missions);

public sealed record StartRoleplayRequest(
    string ScenarioId,
    string InstructionLocale = "uk");

public sealed record SendRoleplayMessageRequest(
    string Content,
    string ClientMessageId);

public sealed record RoleplaySummaryDto(
    int OverallScore,
    bool GoalAchieved,
    IReadOnlyList<string> StrongPhrases,
    IReadOnlyList<string> ImprovementTips,
    string NextStepHint,
    IReadOnlyList<string> CompletedMissionIds);

public sealed record RoleplaySessionSummaryDto(
    Guid Id,
    string ScenarioId,
    int ScenarioVersion,
    string ScenarioTitle,
    Guid ConversationId,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    string Status,
    int CompletedMissionCount,
    int TotalMissionCount,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? FinishedAtUtc);

public sealed record RoleplaySessionDetailDto(
    Guid Id,
    RoleplayScenarioDto Scenario,
    Guid ConversationId,
    string Status,
    IReadOnlyList<RoleplayMissionDto> Missions,
    IReadOnlyList<AiMessageDto> Messages,
    RoleplaySummaryDto? Summary,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? FinishedAtUtc);

public sealed record SendRoleplayMessageResponse(
    RoleplaySessionDetailDto Session,
    AiMessageDto UserMessage,
    AiMessageDto AssistantMessage,
    bool FromIdempotentCache);

// --- AI Writing Review (#89 [AI2]) ---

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

// --- AI Personalized Study Plan (#43 [A06]) ---

public sealed record GenerateStudyPlanRequest(
    string? TargetLanguage = "es",
    string? InstructionLocale = "uk",
    string? LevelCode = "A2",
    int? DailyMinutesOverride = null,
    string? FocusGoal = null);

public sealed record StudyPlanItemDto(
    Guid Id,
    DateOnly ScheduledDate,
    int DayIndex,
    int Position,
    string ActivityType,
    string Title,
    Guid? ContentId,
    string RoutePath,
    int Minutes,
    string Reason,
    bool IsCompleted,
    DateTimeOffset? CompletedAtUtc);

public sealed record StudyPlanDto(
    Guid Id,
    string TargetLanguage,
    string InstructionLocale,
    string LevelCode,
    int Version,
    int DailyMinutesBudget,
    DateOnly FromDate,
    DateOnly ToDate,
    string State,
    string Rationale,
    string PromptVersion,
    string Model,
    string TraceId,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? AcceptedAtUtc,
    IReadOnlyList<StudyPlanItemDto> Items);

public sealed record StudyPlansOverviewDto(
    StudyPlanDto? ActivePlan,
    StudyPlanDto? DraftPlan);

// --- AI Speaking Coach / Pronunciation (#90 [AI3]) ---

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
    int OverallScore,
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
    int OverallScore,
    int AccuracyScore,
    int FluencyScore,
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

// --- Onboarding AI Placement Test ---

public sealed record PlacementQuestionDto(
    string Id,
    string LevelBand,
    string Skill,
    string Prompt,
    IReadOnlyList<string> Options);

public sealed record PlacementTestDto(
    string TargetLanguage,
    string InstructionLocale,
    IReadOnlyList<PlacementQuestionDto> Questions);

public sealed record PlacementAnswerSubmission(
    string QuestionId,
    int SelectedOptionIndex);

public sealed record EvaluatePlacementRequest(
    string TargetLanguage = "es",
    string InstructionLocale = "uk",
    IReadOnlyList<PlacementAnswerSubmission>? Answers = null,
    string? SelfNote = null);

public sealed record PlacementLevelBreakdownDto(
    string LevelCode,
    int Correct,
    int Total);

public sealed record PlacementEvaluationResultDto(
    string RecommendedLevel,
    int ScorePercent,
    int CorrectCount,
    int TotalQuestions,
    string Summary,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> FocusAreas,
    IReadOnlyList<PlacementLevelBreakdownDto> Breakdown,
    string Model,
    string TraceId,
    bool UsedAiEvaluation);

public sealed record TranslationBatchItem(TranslationResultDto? Result, string? ErrorCode);
