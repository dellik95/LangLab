using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Primitives;

namespace LangLab.Ai.Domain.Entities;

public sealed class AiMessage : Entity<Guid>
{
    private AiMessage() { }

    public Guid? ReplyToMessageId { get; private set; }
    public int Attempt { get; private set; }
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

    public void BindReply(AiMessage user)
    {
        if (Role != AiMessageRole.Assistant || user.Role != AiMessageRole.User ||
            user.ConversationId != ConversationId || Sequence <= user.Sequence || ReplyToMessageId != null)
            throw new InvalidOperationException("Invalid conversation turn.");
        ReplyToMessageId = user.Id;
    }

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
        Attempt++;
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
