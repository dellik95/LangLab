using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Application.PasswordRecovery;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Repositories;

public sealed class PasswordRecoveryRepository(IdentityDbContext dbContext) : IPasswordRecoveryRepository
{
    public Task<User?> FindActiveUserByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default) =>
        dbContext.Users
            .Include(u => u.Profile)
            .SingleOrDefaultAsync(
                u => u.NormalizedEmail == normalizedEmail && u.Status == UserStatus.Active,
                cancellationToken);

    public async Task<(SecurityToken Token, User User)?> FindResetTokenWithUserAsync(
        string tokenHash,
        CancellationToken cancellationToken = default)
    {
        var token = await dbContext.SecurityTokens
            .SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

        if (token is null)
        {
            return null;
        }

        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == token.UserId, cancellationToken);

        return user is null ? null : (token, user);
    }

    public async Task ReplaceResetTokenWithOutboxAsync(
        Guid userId,
        SecurityToken newToken,
        string outboxType,
        string outboxPayloadJson,
        string dedupeKey,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.SecurityTokens
            .Where(t => t.UserId == userId && t.Purpose == SecurityTokenPurpose.ResetPassword && t.ConsumedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in existing)
        {
            token.Consume(nowUtc);
        }

        dbContext.SecurityTokens.Add(newToken);
        dbContext.OutboxMessages.Add(new OutboxMessage
        {
            Type = outboxType,
            PayloadJson = outboxPayloadJson,
            OccurredAtUtc = nowUtc,
            DedupeKey = dedupeKey
        });

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task CompletePasswordResetAndRevokeSessionsAsync(
        User user,
        SecurityToken consumedToken,
        DateTimeOffset nowUtc,
        string traceId,
        CancellationToken cancellationToken = default)
    {
        var activeSessions = await dbContext.RefreshSessions
            .Where(s => s.UserId == user.Id && s.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var session in activeSessions)
        {
            session.Revoke(nowUtc);
        }

        dbContext.AuditEntries.Add(AuditEntry.Create(
            user.Id,
            user.Id,
            AuditAction.PasswordResetCompleted,
            oldValueJson: null,
            newValueJson: $"{{\"revokedSessions\":{activeSessions.Count}}}",
            traceId: traceId,
            createdAtUtc: nowUtc));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
