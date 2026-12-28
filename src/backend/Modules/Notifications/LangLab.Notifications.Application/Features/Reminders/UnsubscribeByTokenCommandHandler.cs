using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Notifications.Application.Features.Reminders;

public sealed class UnsubscribeByTokenCommandHandler(
    IRemindersRepository repository,
    IClock clock)
{
    public async Task<Outcome<UnsubscribeResultDto>> HandleAsync(
        string token,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return (DomainFailure)ValidationFailure.ForField("token", "Unsubscribe token is required.");
        }

        var pref = await repository.FindPreferenceByUnsubscribeTokenAsync(token.Trim(), cancellationToken);
        if (pref is null)
        {
            return (DomainFailure)new NotFoundFailure("notifications.invalid_token", "Invalid or expired unsubscribe link.");
        }

        pref.UnsubscribeAllEmail(clock.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);

        return new UnsubscribeResultDto(true, "You have been unsubscribed from LangLab study reminder emails.");
    }
}
