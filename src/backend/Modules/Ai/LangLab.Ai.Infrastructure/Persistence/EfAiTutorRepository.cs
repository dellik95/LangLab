using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class EfAiTutorRepository(AiDbContext dbContext) : IAiTutorRepository
{
    public async Task<IReadOnlyList<AiConversation>> GetUserConversationsAsync(
        Guid ownerId,
        int limit,
        CancellationToken cancellationToken = default) =>
        await dbContext.AiConversations
            .AsNoTracking()
            .Where(c => c.OwnerId == ownerId)
            .OrderByDescending(c => c.UpdatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public async Task<AiConversation?> FindConversationByIdAsync(
        Guid conversationId,
        bool includeMessages,
        CancellationToken cancellationToken = default)
    {
        IQueryable<AiConversation> query = dbContext.AiConversations;
        if (includeMessages)
        {
            query = query.Include(c => c.Messages);
        }

        return await query.FirstOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
    }

    public Task AddConversationAsync(AiConversation conversation, CancellationToken cancellationToken = default)
    {
        dbContext.AiConversations.Add(conversation);
        return Task.CompletedTask;
    }

    public Task<AiMessage?> FindMessageByClientIdAsync(
        Guid conversationId,
        string clientMessageId,
        CancellationToken cancellationToken = default) =>
        dbContext.AiMessages
            .FirstOrDefaultAsync(
                m => m.ConversationId == conversationId && m.ClientMessageId == clientMessageId,
                cancellationToken);

    public Task<AiMessage?> FindAssistantReplyAfterAsync(
        Guid conversationId,
        int userSequence,
        CancellationToken cancellationToken = default) =>
        dbContext.AiMessages
            .Where(m => m.ConversationId == conversationId &&
                        m.Sequence > userSequence &&
                        m.Role == AiMessageRole.Assistant &&
                        m.State == AiMessageState.Completed)
            .OrderBy(m => m.Sequence)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<int> GetNextSequenceAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        var maxSeq = await dbContext.AiMessages
            .Where(m => m.ConversationId == conversationId)
            .Select(m => (int?)m.Sequence)
            .MaxAsync(cancellationToken);

        return (maxSeq ?? 0) + 1;
    }

    public Task AddMessageAsync(AiMessage message, CancellationToken cancellationToken = default)
    {
        dbContext.AiMessages.Add(message);
        return Task.CompletedTask;
    }

    public async Task<bool> DeleteConversationAsync(
        Guid ownerId,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        var conversation = await dbContext.AiConversations
            .FirstOrDefaultAsync(c => c.Id == conversationId && c.OwnerId == ownerId, cancellationToken);

        if (conversation is null)
        {
            return false;
        }

        dbContext.AiConversations.Remove(conversation);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
