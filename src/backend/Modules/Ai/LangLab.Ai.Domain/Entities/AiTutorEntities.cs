using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

/// <summary>
/// Persistent AI Tutor conversation owned by a single student (#40 [A03]).
/// Preserves targetLanguage, instructionLocale, CEFR level, mode, and ordered message sequence.
/// </summary>
public sealed class AiConversation : Entity<Guid>
{
    private readonly List<AiMessage> _messages = [];

    private AiConversation() { }

    public Guid OwnerId { get; private set; }
    public string TargetLanguage { get; private set; } = "es";
    public string InstructionLocale { get; private set; } = "uk";
    public string LevelCode { get; private set; } = "A2";
    public string Mode { get; private set; } = "practice";
    public string Title { get; private set; } = string.Empty;
    public string? LastMessagePreview { get; private set; }
    public int MessageCount { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<AiMessage> Messages => _messages.AsReadOnly();

    public static AiConversation Create(
        Guid ownerId,
        string targetLanguage,
        string instructionLocale,
        string levelCode,
        string mode,
        string title,
        DateTimeOffset nowUtc) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            OwnerId = ownerId,
            TargetLanguage = targetLanguage.Trim().ToLowerInvariant(),
            InstructionLocale = instructionLocale.Trim().ToLowerInvariant(),
            LevelCode = levelCode.Trim().ToUpperInvariant(),
            Mode = mode.Trim().ToLowerInvariant(),
            Title = title.Trim(),
            MessageCount = 0,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };

    public void UpdateSummary(string? titleIfDefault, string preview, int totalMessages, DateTimeOffset nowUtc)
    {
        if (!string.IsNullOrWhiteSpace(titleIfDefault))
        {
            Title = titleIfDefault.Trim();
        }

        LastMessagePreview = preview.Length > 180 ? preview[..180] : preview;
        MessageCount = totalMessages;
        UpdatedAtUtc = nowUtc;
    }
}

public sealed class AiMessage : Entity<Guid>
{
    private AiMessage() { }

    public Guid ConversationId { get; private set; }
    public AiMessageRole Role { get; private set; }
    public int Sequence { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public AiMessageState State { get; private set; } = AiMessageState.Pending;
    public string? ClientMessageId { get; private set; }
    public string? MetadataJson { get; private set; }
    public string? PromptVersion { get; private set; }
    public string? Model { get; private set; }
    public string? TraceId { get; private set; }
    public string? ErrorCode { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static AiMessage CreateUser(
        Guid conversationId,
        int sequence,
        string content,
        string clientMessageId,
        DateTimeOffset nowUtc) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            ConversationId = conversationId,
            Role = AiMessageRole.User,
            Sequence = sequence,
            Content = content.Trim(),
            State = AiMessageState.Pending,
            ClientMessageId = clientMessageId.Trim(),
            CreatedAtUtc = nowUtc
        };

    public static AiMessage CreateAssistant(
        Guid conversationId,
        int sequence,
        string content,
        string metadataJson,
        string promptVersion,
        string model,
        string traceId,
        DateTimeOffset nowUtc) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            ConversationId = conversationId,
            Role = AiMessageRole.Assistant,
            Sequence = sequence,
            Content = content.Trim(),
            State = AiMessageState.Completed,
            MetadataJson = metadataJson,
            PromptVersion = promptVersion,
            Model = model,
            TraceId = traceId,
            CreatedAtUtc = nowUtc
        };

    public void MarkCompleted(string? traceId = null)
    {
        State = AiMessageState.Completed;
        ErrorCode = null;
        if (!string.IsNullOrWhiteSpace(traceId))
        {
            TraceId = traceId;
        }
    }

    public void MarkPendingForRetry()
    {
        State = AiMessageState.Pending;
        ErrorCode = null;
    }

    public void MarkFailed(string errorCode, string? traceId = null)
    {
        State = AiMessageState.Failed;
        ErrorCode = errorCode;
        if (!string.IsNullOrWhiteSpace(traceId))
        {
            TraceId = traceId;
        }
    }

    public void MarkCancelled()
    {
        State = AiMessageState.Cancelled;
    }
}
