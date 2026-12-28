using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Contracts;
using LangLab.Notifications.Domain.Entities;
using static LangLab.Notifications.Application.Features.Reminders.RemindersRules;

namespace LangLab.Notifications.Application.Features.Reminders;

public sealed class SendTestReminderCommandHandler(
    IRemindersRepository repository,
    INotificationRecipientReader recipients,
    IEmailSender emailSender,
    IClock clock)
{
    public async Task<Outcome<TestReminderResultDto>> HandleAsync(
        Guid userId,
        string publicBaseUrl,
        CancellationToken cancellationToken = default)
    {
        var user = await recipients.FindActiveRecipientAsync(userId, cancellationToken);
        if (user is null)
        {
            return (DomainFailure)new NotFoundFailure("identity.user_not_found", "User not found.");
        }

        var pref = await repository.FindPreferenceByUserIdAsync(userId, cancellationToken);
        if (pref is null)
        {
            pref = ReminderPreference.CreateDefault(userId, user.Timezone, clock.UtcNow);
            if (!await repository.TryCreatePreferenceAsync(pref, cancellationToken))
            {
                pref = await repository.FindPreferenceByUserIdAsync(userId, cancellationToken);
                if (pref is null)
                    return (DomainFailure)new ConflictFailure("reminders.conflict", "Reminder settings have changed.");
            }
        }

        var unsubscribeUrl = BuildUnsubscribeUrl(publicBaseUrl, pref.UnsubscribeToken);
        var message = BuildStudyReminderEmail(
            user.Email,
            user.DisplayName,
            user.UiLocale,
            publicBaseUrl,
            unsubscribeUrl);

        await emailSender.SendAsync(message, cancellationToken);
        return new TestReminderResultDto(true, user.Email, unsubscribeUrl);
    }
}
