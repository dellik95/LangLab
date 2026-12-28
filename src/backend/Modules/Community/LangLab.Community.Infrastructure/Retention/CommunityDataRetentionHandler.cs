using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Community.Infrastructure.Persistence;
using LangLab.Identity.Contracts;
using LangLab.Identity.Contracts.Privacy;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Community.Infrastructure.Retention;

public sealed class CommunityDataRetentionHandler(
    CommunityDbContext dbContext,
    ICommunityProfileReader? profiles = null) : IDataRetentionHandler
{
    public static async Task<bool?> HasDeletionReceiptAsync(CommunityDbContext db, Guid id, CancellationToken ct)
    {
        if (!await db.ProcessedMessages.AnyAsync(p => p.MessageId == id && p.HandlerName == DeletionCoverage, ct))
            return false;
        return await db.Set<DeletionReceipt>().AnyAsync(r => r.Id == id, ct) ? true : null;
    }

    public const string DeletionCoverage = "community.user-deletion.v1";
    public string ModuleName => "Community";

    public Task<DataPurgeResult> PurgeExpiredDataAsync(
        DataRetentionPolicyOptions policy,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new DataPurgeResult(ModuleName, 0, 0));

    public async Task<UserDataExportSection> ExportUserDataAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var teamMemberships = await dbContext.TeamMembers.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new { x.TeamId, x.DisplayName, x.Email, x.Role, x.JoinedAtUtc, x.RemovedAtUtc })
            .ToListAsync(cancellationToken);
        var leaderboard = await dbContext.LeaderboardOptIns.AsNoTracking().Where(x => x.UserId == userId)
            .Select(x => new { x.TargetLanguage, x.PublicAlias, x.IsOptedIn })
            .ToListAsync(cancellationToken);

        return new UserDataExportSection(ModuleName, new { teamMemberships, leaderboard });
    }

    public async Task<UserDeletionResult> DeleteOrAnonymizeUserDataAsync(
        Guid requestId,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var receipt = await dbContext.Set<DeletionReceipt>().FindAsync([requestId], cancellationToken);
        if (receipt is not null && await dbContext.ProcessedMessages.AnyAsync(
            x => x.MessageId == requestId && x.HandlerName == DeletionCoverage, cancellationToken))
            return new UserDeletionResult(ModuleName, receipt.RecordsDeleted, receipt.RecordsAnonymized);

        var deleted = receipt?.RecordsDeleted ?? 0;
        var anonymized = receipt?.RecordsAnonymized ?? 0;
        async Task<int> RemoveAsync<T>(IQueryable<T> rows) where T : class
        {
            var matches = await rows.ToListAsync(cancellationToken);
            dbContext.RemoveRange(matches);
            return matches.Count;
        }

        var emails = await dbContext.TeamMembers.Where(x => x.UserId == userId)
            .Select(x => x.Email.ToLower()).Distinct().ToListAsync(cancellationToken);
        if (profiles is not null && await profiles.FindAsync(userId, cancellationToken) is { } profile)
            emails.Add(profile.Email.Trim().ToLowerInvariant());

        var owned = await dbContext.Teams.Where(t => t.OwnerUserId == userId).ToListAsync(cancellationToken);
        var ownedIds = owned.Select(t => t.Id).ToArray();
        foreach (var team in owned)
        {
            dbContext.Entry(team).Property(t => t.OwnerUserId).CurrentValue = Guid.Empty;
            dbContext.Entry(team).Property(t => t.SubscriptionId).CurrentValue = null;
            dbContext.Entry(team).Property(t => t.Name).CurrentValue = "Unassigned team";
            anonymized++;
        }

        deleted += await RemoveAsync(dbContext.TeamInvitations.Where(x =>
            x.CreatedBy == userId || ownedIds.Contains(x.TeamId) || emails.Contains(x.Email.ToLower())));
        deleted += await RemoveAsync(dbContext.TeamMembers.Where(x => x.UserId == userId));
        deleted += await RemoveAsync(dbContext.LeaderboardOptIns.Where(x => x.UserId == userId));

        foreach (var assignment in await dbContext.TeamCourseAssignments.Where(x => x.AssignedBy == userId).ToListAsync(cancellationToken))
        {
            dbContext.Entry(assignment).Property(x => x.AssignedBy).CurrentValue = Guid.Empty;
            anonymized++;
        }
        foreach (var challenge in await dbContext.GroupChallenges.Where(x => x.CreatedBy == userId).ToListAsync(cancellationToken))
        {
            dbContext.Entry(challenge).Property(x => x.CreatedBy).CurrentValue = Guid.Empty;
            anonymized++;
        }

        var updated = new DeletionReceipt(requestId, deleted, anonymized);
        if (receipt is null) dbContext.Add(updated);
        else dbContext.Entry(receipt).CurrentValues.SetValues(updated);
        dbContext.ProcessedMessages.Add(new ProcessedMessage { MessageId = requestId, HandlerName = DeletionCoverage, ProcessedAtUtc = nowUtc });
        var saved = await dbContext.SaveDeletionAsync(updated, cancellationToken, DeletionCoverage);
        return new UserDeletionResult(ModuleName, saved.RecordsDeleted, saved.RecordsAnonymized);
    }
}
