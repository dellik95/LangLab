using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Tutor;

internal sealed record ConversationTurn(AiMessage User, AiMessage? Reply)
{
    internal static DomainFailure Changed() => (DomainFailure)new ConflictFailure(
        AiErrorCodes.RequestConflict, "Conversation changed. Reload and retry with the same message id.");

    public string RequestId(string mode, Guid scope)
    {
        var original = $"{mode}:{scope:N}:{User.ClientMessageId}";
        if (User.Attempt == 0 && original.Length <= AiLimits.RequestIdMaxLength) return original;
        return $"{mode}:{User.Id:N}:{User.Attempt}";
    }

    public async Task<DomainFailure> RecordFailureAsync(IAiTutorRepository repository, DomainFailure failure, string traceId)
    {
        // A parallel request owns the pending attempt. A provider 429 already released its reservation.
        if (failure.GetCode() == AiErrorCodes.RequestInProgress) return failure;
        User.MarkFailed(failure.GetCode(), traceId);
        await repository.TrySaveTurnAsync(CancellationToken.None);
        return failure;
    }

    public static async Task<Outcome<ConversationTurn>> AcceptAsync(IAiTutorRepository repository,
        AiConversation conversation, string clientId, string text, string? title, DateTimeOffset now, CancellationToken ct,
        ConflictFailure? closed = null)
    {
        if (clientId.Length > AiLimits.RequestIdMaxLength)
            return (DomainFailure)ValidationFailure.ForField("clientMessageId", "Message id is too long.");
        var user = await repository.FindMessageByClientIdAsync(conversation.Id, clientId, ct);
        if (user is { State: AiMessageState.Completed })
        {
            if (user.Content != text) return Changed();
            var reply = await repository.FindReplyAsync(user, ct);
            if (reply == null) return Changed();
            return new ConversationTurn(user, reply);
        }

        if (closed is not null) return (DomainFailure)closed;
        if (user != null)
        {
            if (user.Content != text) return Changed();
            // Resume an interrupted attempt with its original budget key. The gateway owns duplicate detection.
            if (user.State == AiMessageState.Pending) return new ConversationTurn(user, null);
            user.MarkPendingForRetry();
        }
        else
        {
            if (conversation.MessageCount >= AiLimits.TutorMaxMessagesPerConversation)
                return (DomainFailure)ValidationFailure.ForField("conversation", conversation.InstructionLocale == "uk"
                    ? "Досягнуто ліміту повідомлень у цьому діалозі. Створіть нову бесіду."
                    : "This conversation reached its message limit. Please start a new conversation.",
                    AiErrorCodes.ConversationHistoryLimit);
            var sequence = await repository.GetNextSequenceAsync(conversation.Id, ct);
            user = AiMessage.CreateUser(conversation.Id, sequence, text, clientId, now);
            await repository.AddMessageAsync(user, ct);
            conversation.UpdateSummary(conversation.MessageCount == 0 ? title : null, text, sequence, now);
        }
        if (!await repository.TrySaveTurnAsync(ct)) return Changed();
        return new ConversationTurn(user, null);
    }
}
