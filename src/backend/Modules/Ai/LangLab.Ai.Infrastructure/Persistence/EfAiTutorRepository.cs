using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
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

    public async Task<AiMessage?> FindReplyAsync(AiMessage user, CancellationToken ct)
    {
        var replies = dbContext.AiMessages.Where(m => m.ConversationId == user.ConversationId &&
            m.Role == AiMessageRole.Assistant && m.State == AiMessageState.Completed);
        var linked = await replies.SingleOrDefaultAsync(m => m.ReplyToMessageId == user.Id, ct);
        if (linked != null || string.IsNullOrEmpty(user.TraceId)) return linked;
        // A legacy pair is unambiguous only if both sequence and trace match.
        return await replies.SingleOrDefaultAsync(m => m.ReplyToMessageId == null &&
            m.Sequence == user.Sequence + 1 && m.TraceId == user.TraceId, ct);
    }

    public async Task<IReadOnlyList<AiMessage>> GetHistoryAsync(Guid conversationId, int before, int limit, CancellationToken ct) =>
        await dbContext.AiMessages.AsNoTracking().Where(m => m.ConversationId == conversationId &&
            m.Sequence < before && m.State == AiMessageState.Completed)
            .OrderByDescending(m => m.Sequence).Take(limit).OrderBy(m => m.Sequence).ToArrayAsync(ct);

    public async Task<bool> TrySaveTurnAsync(CancellationToken ct)
    {
        try
        {
            await dbContext.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException ||
            ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            dbContext.ChangeTracker.Clear();
            return false;
        }
    }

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
