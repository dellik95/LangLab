using System.Text.Json;

namespace LangLab.Ai.Contracts;

public sealed record TranslateTextRequest(
    string SourceLanguage,
    string TargetLanguage,
    string Text,
    string? LevelCode = null,
    string? Context = null,
    string? InstructionLocale = null,
    string? RequestId = null);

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
    DateTimeOffset CreatedAtUtc);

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
    DateTimeOffset CreatedAtUtc);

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
