using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Domain.Entities;
using static LangLab.Identity.Application.Reminders.RemindersRules;

namespace LangLab.Identity.Application.Reminders;

public sealed class UpdatePreferenceCommandHandler(
    IRemindersRepository repository,
    IClock clock)
{
    public async Task<ReminderPreferenceDto> HandleAsync(
        Guid userId,
        UpdateReminderPreferenceRequest request,
        CancellationToken cancellationToken = default)
    {
        var pref = await repository.FindPreferenceByUserIdAsync(userId, cancellationToken);
        if (pref is null)
        {
            pref = ReminderPreference.CreateDefault(userId, request.Timezone, clock.UtcNow);
            await repository.AddPreferenceAsync(pref, cancellationToken);
        }

        var daysCsv = request.DaysOfWeek is { Count: > 0 }
            ? string.Join(",", request.DaysOfWeek.Select(d => d.Trim()).Where(d => d.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
            : "Mon,Tue,Wed,Thu,Fri";

        pref.Update(
            request.EmailEnabled,
            request.PushEnabled,
            request.PreferredLocalTime,
            request.Timezone,
            daysCsv,
            request.StreakRiskEnabled,
            request.SrsDueEnabled,
            request.QuietHoursStart,
            request.QuietHoursEnd,
            clock.UtcNow);

        await repository.SaveChangesAsync(cancellationToken);
        var pushCount = await repository.CountPushSubscriptionsAsync(userId, cancellationToken);
        return Map(pref, pushCount);
    }
}
