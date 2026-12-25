using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Application.Features.Register;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Repositories;

public sealed class RegistrationRepository(IdentityDbContext dbContext) : IRegistrationRepository
{

    public Task<bool> ExistsByNormalizedEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
        dbContext.Users.AsNoTracking().AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

    public async Task<bool> TryPersistNewUserAsync(User user, CancellationToken cancellationToken = default)
    {
        dbContext.Users.Add(user);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            dbContext.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<bool> TryPersistNewUserWithOutboxAsync(
        User user,
        SecurityToken verificationToken,
        string outboxType,
        string outboxPayloadJson,
        string dedupeKey,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken = default)
    {
        dbContext.Users.Add(user);
        dbContext.SecurityTokens.Add(verificationToken);
        dbContext.OutboxMessages.Add(new OutboxMessage
        {
            Type = outboxType,
            PayloadJson = outboxPayloadJson,
            OccurredAtUtc = occurredAtUtc,
            DedupeKey = dedupeKey
        });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            dbContext.ChangeTracker.Clear();
            return false;
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException sqlEx &&
        SqlServerErrors.IsUniqueViolation(sqlEx.Number);
}
