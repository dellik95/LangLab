using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Domain.Helpers;
using System.Text.Json;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Application.Constants;
using Microsoft.Data.SqlClient;
using LangLab.Identity.Application.Reminders;
using LangLab.Identity.Domain.Entities;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Identity.Infrastructure.Repositories;

public sealed class RemindersRepository(IdentityDbContext dbContext) : IRemindersRepository
{
    public Task<ReminderPreference?> FindPreferenceByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.ReminderPreferences.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

    public Task<ReminderPreference?> FindPreferenceByUnsubscribeTokenAsync(string token, CancellationToken cancellationToken = default) =>
        dbContext.ReminderPreferences.FirstOrDefaultAsync(p => p.UnsubscribeToken == token, cancellationToken);

    public async Task<bool> TryCreatePreferenceAsync(ReminderPreference preference, CancellationToken cancellationToken)
    {
        dbContext.ReminderPreferences.Add(preference);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            dbContext.Entry(preference).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<bool> TryUpdatePreferenceAsync(ReminderPreference preference, DateTimeOffset original, CancellationToken cancellationToken)
    {
        // Keep the entire version check in the UPDATE. A concurrent unsubscribe must win over a stale form.
        dbContext.Entry(preference).State = EntityState.Detached;
        return await dbContext.ReminderPreferences
            .Where(item => item.Id == preference.Id && item.UpdatedAtUtc == original)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.EmailEnabled, preference.EmailEnabled)
                .SetProperty(x => x.PushEnabled, preference.PushEnabled)
                .SetProperty(x => x.PreferredLocalTime, preference.PreferredLocalTime)
                .SetProperty(x => x.Timezone, preference.Timezone)
                .SetProperty(x => x.DaysOfWeekCsv, preference.DaysOfWeekCsv)
                .SetProperty(x => x.StreakRiskEnabled, preference.StreakRiskEnabled)
                .SetProperty(x => x.SrsDueEnabled, preference.SrsDueEnabled)
                .SetProperty(x => x.QuietHoursStart, preference.QuietHoursStart)
                .SetProperty(x => x.QuietHoursEnd, preference.QuietHoursEnd)
                .SetProperty(x => x.UpdatedAtUtc, preference.UpdatedAtUtc), cancellationToken) == 1;
    }

    public Task<int> CountPushSubscriptionsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        dbContext.PushSubscriptions.AsNoTracking().CountAsync(p => p.UserId == userId, cancellationToken);

    public Task<PushSubscription?> FindPushSubscriptionByEndpointAsync(Guid userId, string endpoint, CancellationToken cancellationToken = default) =>
        dbContext.PushSubscriptions.FirstOrDefaultAsync(p => p.UserId == userId && p.Endpoint == endpoint, cancellationToken);

    public Task AddPushSubscriptionAsync(PushSubscription subscription, CancellationToken cancellationToken = default)
    {
        dbContext.PushSubscriptions.Add(subscription);
        return Task.CompletedTask;
    }

    public Task RemovePushSubscriptionAsync(PushSubscription subscription, CancellationToken cancellationToken = default)
    {
        dbContext.PushSubscriptions.Remove(subscription);
        return Task.CompletedTask;
    }

    public async Task<(string Email, string DisplayName, string UiLocale, string Timezone)?> FindUserRecipientAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var row = await dbContext.Users
            .AsNoTracking()
            .Include(u => u.Profile)
            .Where(u => u.Id == userId && u.Status == UserStatus.Active)
            .Select(u => new
            {
                u.Email,
                DisplayName = u.Profile != null ? u.Profile.DisplayName : u.Email,
                UiLocale = u.Profile != null ? u.Profile.UiLocale : "uk",
                Timezone = u.Profile != null ? u.Profile.Timezone : "Europe/Kyiv"
            })
            .SingleOrDefaultAsync(cancellationToken);

        return row is null ? null : (row.Email, row.DisplayName, row.UiLocale, row.Timezone);
    }

    public async Task<IReadOnlyList<(ReminderPreference Pref, string Email, string DisplayName, string UiLocale)>> GetEmailEnabledPreferencesAsync(
        CancellationToken cancellationToken = default)
    {
        var list = await (
            from p in dbContext.ReminderPreferences.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on p.UserId equals u.Id
            join prof in dbContext.UserProfiles.AsNoTracking() on u.Id equals prof.UserId into profGroup
            from prof in profGroup.DefaultIfEmpty()
            where p.EmailEnabled && u.Status == UserStatus.Active
            select new
            {
                Pref = p,
                u.Email,
                DisplayName = prof != null ? prof.DisplayName : u.Email,
                UiLocale = prof != null ? prof.UiLocale : "uk"
            }
        ).ToListAsync(cancellationToken);

        return list.Select(x => (x.Pref, x.Email, x.DisplayName, x.UiLocale)).ToArray();
    }

    public Task<bool> HasDeliveryAsync(
        Guid userId,
        string reminderType,
        string targetLanguage,
        string localDate,
        CancellationToken cancellationToken = default) =>
        dbContext.ReminderDeliveries
            .AsNoTracking()
            .AnyAsync(d =>
                d.UserId == userId
                && d.ReminderType == reminderType
                && d.TargetLanguage == targetLanguage
                && d.LocalDate == localDate,
                cancellationToken);

    public Task AddDeliveryAsync(ReminderDelivery delivery, CancellationToken cancellationToken = default)
    {
        dbContext.ReminderDeliveries.Add(delivery);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);

    public async Task EnqueueStudyReminderAsync(Guid userId, DateOnly localDate, DateTimeOffset now, CancellationToken ct)
    {
        var date = ReminderDelivery.DateKey(localDate);
        var key = $"{OutboxMessageTypes.StudyPrefix(userId)}{date}";
        var id = HashingHelpers.StableId(key);
        if (await dbContext.OutboxMessages.AnyAsync(m => m.Id == id, ct) ||
            await dbContext.ReminderDeliveries.AnyAsync(d => d.UserId == userId &&
                d.ReminderType == ReminderDelivery.DailyStudy && d.LocalDate == date, ct)) return;
        var message = new OutboxMessage
        {
            Id = id,
            Type = OutboxMessageTypes.StudyReminder,
            OccurredAtUtc = now,
            DedupeKey = key,
            PayloadJson = JsonSerializer.Serialize(new StudyReminder(userId, localDate))
        };
        dbContext.OutboxMessages.Add(message);
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && SqlServerErrors.IsUniqueViolation(sql.Number))
        {
            dbContext.Entry(message).State = EntityState.Detached;
            if (!await dbContext.OutboxMessages.AnyAsync(m => m.Id == id, ct)) throw;
        }
    }
}
