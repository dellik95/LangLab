using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Reminders;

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
    Task EnqueueStudyReminderAsync(Guid userId, DateOnly localDate, DateTimeOffset now, CancellationToken ct);
    Task<bool> HasDeliveryAsync(Guid userId, string reminderType, string targetLanguage, string localDate, CancellationToken cancellationToken = default);
    Task AddDeliveryAsync(ReminderDelivery delivery, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
