using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Domain.Entities;
using static LangLab.Identity.Application.Reminders.RemindersRules;

namespace LangLab.Identity.Application.Reminders;

public sealed class GetOrCreatePreferenceCommandHandler(
    IRemindersRepository repository,
    IClock clock)
{
    public async Task<ReminderPreferenceDto> HandleAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var pref = await repository.FindPreferenceByUserIdAsync(userId, cancellationToken);
        if (pref is null)
        {
            var user = await repository.FindUserRecipientAsync(userId, cancellationToken);
            pref = ReminderPreference.CreateDefault(userId, user?.Timezone, clock.UtcNow);
            await repository.AddPreferenceAsync(pref, cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }

        var pushCount = await repository.CountPushSubscriptionsAsync(userId, cancellationToken);
        return Map(pref, pushCount);
    }
}
