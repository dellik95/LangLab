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

public interface IRemindersRepository
{
    Task<ReminderPreference?> FindPreferenceByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ReminderPreference?> FindPreferenceByUnsubscribeTokenAsync(string token, CancellationToken cancellationToken = default);
    Task AddPreferenceAsync(ReminderPreference preference, CancellationToken cancellationToken = default);
    Task<int> CountPushSubscriptionsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<PushSubscription?> FindPushSubscriptionByEndpointAsync(Guid userId, string endpoint, CancellationToken cancellationToken = default);
    Task AddPushSubscriptionAsync(PushSubscription subscription, CancellationToken cancellationToken = default);
    Task RemovePushSubscriptionAsync(PushSubscription subscription, CancellationToken cancellationToken = default);
    Task<(string Email, string DisplayName, string UiLocale, string Timezone)?> FindUserRecipientAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(ReminderPreference Pref, string Email, string DisplayName, string UiLocale)>> GetEmailEnabledPreferencesAsync(CancellationToken cancellationToken = default);
    Task<bool> HasDeliveryAsync(Guid userId, string reminderType, string targetLanguage, string localDate, CancellationToken cancellationToken = default);
    Task AddDeliveryAsync(ReminderDelivery delivery, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
