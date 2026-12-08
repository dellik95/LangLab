namespace LangLab.Ai.Contracts;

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
