using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.Tutor;

public interface IAiTutorRepository
{
    Task<IReadOnlyList<AiConversation>> GetUserConversationsAsync(Guid ownerId, int limit, CancellationToken cancellationToken = default);
    Task<AiConversation?> FindConversationByIdAsync(Guid conversationId, bool includeMessages, CancellationToken cancellationToken = default);
    Task AddConversationAsync(AiConversation conversation, CancellationToken cancellationToken = default);
    Task<AiMessage?> FindMessageByClientIdAsync(Guid conversationId, string clientMessageId, CancellationToken cancellationToken = default);
    Task<AiMessage?> FindReplyAsync(AiMessage user, CancellationToken ct);
    Task<IReadOnlyList<AiMessage>> GetHistoryAsync(Guid conversationId, int before, int limit, CancellationToken ct);
    Task<bool> TrySaveTurnAsync(CancellationToken ct);
    Task<int> GetNextSequenceAsync(Guid conversationId, CancellationToken cancellationToken = default);
    Task AddMessageAsync(AiMessage message, CancellationToken cancellationToken = default);
    Task<bool> DeleteConversationAsync(Guid ownerId, Guid conversationId, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
