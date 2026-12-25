using System.Globalization;
using LangLab.Notifications.Domain.Entities;

namespace LangLab.Notifications.Application.Features.Reminders;

public sealed record StudyReminder(Guid UserId, DateOnly ScheduledDate);

public static class ReminderSchedule
{
    // One daily notification per person. Spring gaps move to the first valid minute.
    // The earlier instant wins during an autumn overlap.
    public static readonly TimeSpan DispatchWindow = TimeSpan.FromMinutes(15);
    private const int DayAbbreviationLength = 3;

    public static IReadOnlyList<string> DayCodes { get; } = Enum.GetValues<DayOfWeek>()
        .OrderBy(day => day == DayOfWeek.Sunday ? int.MaxValue : (int)day)
        .Select(day => day.ToString()[..DayAbbreviationLength]).ToArray();

    public static bool IsQuiet(DateTimeOffset now, ReminderPreference preference)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(preference.Timezone, out var zone) ||
            !TimeOnly.TryParse(preference.QuietHoursStart, CultureInfo.InvariantCulture, out var start) ||
            !TimeOnly.TryParse(preference.QuietHoursEnd, CultureInfo.InvariantCulture, out var end))
            return true;

        var local = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        return local.IsBetween(start, end);
    }

    public static DateOnly? DueDate(DateTimeOffset now, string timezone, string time, string days)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(timezone, out var zone) ||
            !TimeOnly.TryParse(time, CultureInfo.InvariantCulture, DateTimeStyles.None, out var preferred))
            return null;

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        foreach (var date in new[] { today, today.AddDays(-1) })
        {
            if (!days.Split(',', StringSplitOptions.TrimEntries).Contains(
                    date.DayOfWeek.ToString()[..DayAbbreviationLength], StringComparer.OrdinalIgnoreCase)) continue;

            var local = date.ToDateTime(preferred);
            while (zone.IsInvalidTime(local)) local = local.AddMinutes(1);
            var offset = zone.IsAmbiguousTime(local) ? zone.GetAmbiguousTimeOffsets(local).Max() : zone.GetUtcOffset(local);
            var elapsed = now - new DateTimeOffset(local, offset);
            if (elapsed >= TimeSpan.Zero && elapsed <= DispatchWindow) return date;
        }

        return null;
    }
}
