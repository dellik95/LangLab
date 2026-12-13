using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Reminders;

public sealed record ReminderPreferenceDto(
    bool EmailEnabled,
    bool PushEnabled,
    string PreferredLocalTime,
    string Timezone,
    IReadOnlyList<string> DaysOfWeek,
    bool StreakRiskEnabled,
    bool SrsDueEnabled,
    string QuietHoursStart,
    string QuietHoursEnd,
    int ActivePushSubscriptions,
    DateTimeOffset UpdatedAtUtc);
public sealed record UpdateReminderPreferenceRequest(
    bool EmailEnabled,
    bool PushEnabled,
    string PreferredLocalTime,
    string Timezone,
    IReadOnlyList<string> DaysOfWeek,
    bool StreakRiskEnabled,
    bool SrsDueEnabled,
    string QuietHoursStart,
    string QuietHoursEnd);
public sealed record RegisterPushSubscriptionRequest(
    string Endpoint,
    string P256dh,
    string Auth);
public sealed record UnsubscribeResultDto(bool Unsubscribed, string Message);
public sealed record TestReminderResultDto(bool Sent, string RecipientEmail, string UnsubscribeUrl);
