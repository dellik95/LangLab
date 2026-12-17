using LangLab.BuildingBlocks.Application.Abstractions;

namespace LangLab.Identity.Application.Reminders;

public sealed class DispatchDueReminders(IRemindersRepository repo, IClock clock)
{
    public async Task HandleAsync(CancellationToken ct)
    {
        var nowUtc = clock.UtcNow;
        foreach (var (pref, _, _, _) in await repo.GetEmailEnabledPreferencesAsync(ct))
        {
            var date = ReminderSchedule.DueDate(nowUtc, pref.Timezone, pref.PreferredLocalTime, pref.DaysOfWeekCsv);
            if (date.HasValue && !ReminderSchedule.IsQuiet(nowUtc, pref))
                await repo.EnqueueStudyReminderAsync(pref.UserId, date.Value, nowUtc, ct);
        }
    }
}
