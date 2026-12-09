using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Application.Verification;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Repositories;

public sealed class VerificationRepository(IdentityDbContext dbContext) : IVerificationRepository
{
    public async Task<(SecurityToken Token, User User)?> FindVerificationTokenWithUserAsync(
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

    public Task<User?> FindPendingUserByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default) =>
        dbContext.Users
            .Include(u => u.Profile)
            .SingleOrDefaultAsync(
                u => u.NormalizedEmail == normalizedEmail && u.Status == UserStatus.Pending,
                cancellationToken);

    public Task SaveVerificationAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);

    public async Task ReplaceVerificationTokenWithOutboxAsync(
        Guid userId,
        SecurityToken newToken,
        string outboxType,
        string outboxPayloadJson,
        string dedupeKey,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var existingTokens = await dbContext.SecurityTokens
            .Where(t => t.UserId == userId && t.Purpose == SecurityTokenPurpose.VerifyEmail && t.ConsumedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var existing in existingTokens)
        {
            existing.Consume(nowUtc);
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
}
