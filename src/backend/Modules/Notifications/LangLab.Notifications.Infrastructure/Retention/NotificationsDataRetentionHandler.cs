using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Notifications.Application.Common.Constants;
using LangLab.Notifications.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Notifications.Infrastructure.Retention;

public sealed class NotificationsDataRetentionHandler(NotificationsDbContext dbContext) : IDataRetentionHandler
{
    public static async Task<bool?> HasDeletionReceiptAsync(NotificationsDbContext db, Guid id, CancellationToken ct)
    {
        if (!await db.ProcessedMessages.AnyAsync(p => p.MessageId == id && p.HandlerName == DeletionCoverage, ct))
            return false;
        return await db.Set<DeletionReceipt>().AnyAsync(r => r.Id == id, ct) ? true : null;
    }

    public const string DeletionCoverage = "notifications.user-deletion.v1";
    public string ModuleName => "Notifications";

    public Task<DataPurgeResult> PurgeExpiredDataAsync(
        DataRetentionPolicyOptions policy,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new DataPurgeResult(ModuleName, 0, 0));

    public async Task<UserDataExportSection> ExportUserDataAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var preference = await dbContext.ReminderPreferences
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .Select(x => new
            {
                x.EmailEnabled,
                x.PushEnabled,
                x.PreferredLocalTime,
                x.Timezone,
                x.DaysOfWeekCsv,
                x.StreakRiskEnabled,
                x.SrsDueEnabled,
                x.QuietHoursStart,
                x.QuietHoursEnd,
                x.UpdatedAtUtc
            })
            .SingleOrDefaultAsync(cancellationToken);

        var pushSubscriptionsCount = await dbContext.PushSubscriptions
            .AsNoTracking()
            .CountAsync(x => x.UserId == userId, cancellationToken);

        return new UserDataExportSection(ModuleName, new { preference, pushSubscriptionsCount });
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

        var reminderPrefs = await dbContext.ReminderPreferences.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (reminderPrefs.Count > 0) { deleted += reminderPrefs.Count; dbContext.ReminderPreferences.RemoveRange(reminderPrefs); }

        var pushSubs = await dbContext.PushSubscriptions.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (pushSubs.Count > 0) { deleted += pushSubs.Count; dbContext.PushSubscriptions.RemoveRange(pushSubs); }

        var reminderDeliveries = await dbContext.ReminderDeliveries.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (reminderDeliveries.Count > 0) { deleted += reminderDeliveries.Count; dbContext.ReminderDeliveries.RemoveRange(reminderDeliveries); }

        var studyPrefix = NotificationsOutboxConstants.StudyPrefix(userId);
        var pendingStudyEmails = await dbContext.OutboxMessages
            .Where(m => m.Type == NotificationsOutboxConstants.StudyReminder && m.DedupeKey != null && m.DedupeKey.StartsWith(studyPrefix))
            .ToListAsync(cancellationToken);
        if (pendingStudyEmails.Count > 0) { deleted += pendingStudyEmails.Count; dbContext.OutboxMessages.RemoveRange(pendingStudyEmails); }

        var updated = new DeletionReceipt(requestId, deleted, anonymized);
        if (receipt is null) dbContext.Add(updated);
        else dbContext.Entry(receipt).CurrentValues.SetValues(updated);
        dbContext.ProcessedMessages.Add(new ProcessedMessage { MessageId = requestId, HandlerName = DeletionCoverage, ProcessedAtUtc = nowUtc });
        var saved = await dbContext.SaveDeletionAsync(updated, cancellationToken, DeletionCoverage);
        return new UserDeletionResult(ModuleName, saved.RecordsDeleted, saved.RecordsAnonymized);
    }
}
