using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts;
using LangLab.Notifications.Domain.Entities;
using static LangLab.Notifications.Application.Features.Reminders.RemindersRules;

namespace LangLab.Notifications.Application.Features.Reminders;

public sealed class GetOrCreatePreferenceCommandHandler(
    IRemindersRepository repository,
    INotificationRecipientReader recipients,
    IClock clock)
{
    public async Task<ReminderPreferenceDto> HandleAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var pref = await repository.FindPreferenceByUserIdAsync(userId, cancellationToken);
        if (pref is null)
        {
            var user = await recipients.FindActiveRecipientAsync(userId, cancellationToken);
            pref = ReminderPreference.CreateDefault(userId, user?.Timezone, clock.UtcNow);
            if (!await repository.TryCreatePreferenceAsync(pref, cancellationToken))
                pref = await repository.FindPreferenceByUserIdAsync(userId, cancellationToken)
                    ?? throw new InvalidOperationException("The concurrent reminder update could not be read.");
        }

        var pushCount = await repository.CountPushSubscriptionsAsync(userId, cancellationToken);
        return Map(pref, pushCount);
    }
}
