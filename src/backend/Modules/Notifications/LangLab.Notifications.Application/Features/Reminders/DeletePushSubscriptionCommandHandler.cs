using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Notifications.Application.Features.Reminders;

public sealed class DeletePushSubscriptionCommandHandler(IRemindersRepository repository)
{
    public async Task<CommandOutcome> HandleAsync(
        Guid userId,
        string endpoint,
        CancellationToken cancellationToken = default)
    {
        var existing = await repository.FindPushSubscriptionByEndpointAsync(userId, endpoint.Trim(), cancellationToken);
        if (existing is not null)
        {
            await repository.RemovePushSubscriptionAsync(existing, cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }

        return Success.Value;
    }
}
