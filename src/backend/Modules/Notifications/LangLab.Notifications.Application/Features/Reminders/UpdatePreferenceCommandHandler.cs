using System.Globalization;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Notifications.Domain.Entities;
using static LangLab.Notifications.Application.Features.Reminders.RemindersRules;

namespace LangLab.Notifications.Application.Features.Reminders;

public sealed class UpdatePreferenceCommandHandler(
    IRemindersRepository repository,
    IClock clock)
{
    public async Task<Outcome<ReminderPreferenceDto>> HandleAsync(
        Guid userId,
        UpdateReminderPreferenceRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Timezone) || !TimeZoneInfo.TryFindSystemTimeZoneById(request.Timezone, out _))
            return (DomainFailure)ValidationFailure.ForField("timezone", "Choose a valid time zone.");
        if (!IsTime(request.PreferredLocalTime))
            return (DomainFailure)ValidationFailure.ForField("preferredLocalTime", "Choose a valid reminder time.");
        if (!IsTime(request.QuietHoursStart) || !IsTime(request.QuietHoursEnd) || request.QuietHoursStart == request.QuietHoursEnd)
            return (DomainFailure)ValidationFailure.ForField("quietHoursEnd", "Choose a valid quiet period.");
        if (request.DaysOfWeek is not { Count: > 0 } ||
            request.DaysOfWeek.Any(day => !ReminderSchedule.DayCodes.Contains(day, StringComparer.OrdinalIgnoreCase)))
            return (DomainFailure)ValidationFailure.ForField("daysOfWeek", "Choose one or more valid weekdays.");

        var saved = await repository.FindPreferenceByUserIdAsync(userId, cancellationToken);
        if (request.ExpectedUpdatedAtUtc is { } expected && saved?.UpdatedAtUtc != expected)
            return Conflict();

        var now = clock.UtcNow;
        var pref = saved ?? ReminderPreference.CreateDefault(userId, request.Timezone, now);
        var original = pref.UpdatedAtUtc;
        var days = ReminderSchedule.DayCodes.Where(day => request.DaysOfWeek.Contains(day, StringComparer.OrdinalIgnoreCase));
        pref.Update(request.EmailEnabled, request.PushEnabled, request.PreferredLocalTime,
            request.Timezone, string.Join(",", days), request.StreakRiskEnabled, request.SrsDueEnabled,
            request.QuietHoursStart, request.QuietHoursEnd, now);
        var success = saved is null
            ? await repository.TryCreatePreferenceAsync(pref, cancellationToken)
            : await repository.TryUpdatePreferenceAsync(pref, original, cancellationToken);
        if (!success) return Conflict();

        return Map(pref, await repository.CountPushSubscriptionsAsync(userId, cancellationToken));
    }

    private static DomainFailure Conflict() => new ConflictFailure("reminders.conflict", "Reminder settings have changed.");

    private static bool IsTime(string? value) =>
        TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
