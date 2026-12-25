using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts;

namespace LangLab.Notifications.Application.Features.Reminders;

public sealed class DispatchDueReminders(
    IRemindersRepository repo,
    INotificationRecipientReader recipients,
    IClock clock)
{
    public async Task HandleAsync(CancellationToken ct)
    {
        var nowUtc = clock.UtcNow;
        var preferences = await repo.GetEmailEnabledPreferencesAsync(ct);
        if (preferences.Count == 0)
        {
            return;
        }

        var due = new List<(Guid UserId, DateOnly ScheduledDate)>();
        foreach (var pref in preferences)
        {
            var date = ReminderSchedule.DueDate(nowUtc, pref.Timezone, pref.PreferredLocalTime, pref.DaysOfWeekCsv);
            if (date.HasValue && !ReminderSchedule.IsQuiet(nowUtc, pref))
            {
                due.Add((pref.UserId, date.Value));
            }
        }

        if (due.Count == 0)
        {
            return;
        }

        var activeRecipients = await recipients.GetActiveRecipientsAsync(
            due.Select(d => d.UserId).Distinct().ToArray(),
            ct);

        foreach (var (userId, scheduledDate) in due)
        {
            if (activeRecipients.ContainsKey(userId))
            {
                await repo.EnqueueStudyReminderAsync(userId, scheduledDate, nowUtc, ct);
            }
        }
    }
}
