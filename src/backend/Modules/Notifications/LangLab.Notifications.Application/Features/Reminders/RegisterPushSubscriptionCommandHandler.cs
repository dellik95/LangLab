using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Notifications.Domain.Entities;

namespace LangLab.Notifications.Application.Features.Reminders;

public sealed class RegisterPushSubscriptionCommandHandler(
    IRemindersRepository repository,
    IClock clock)
{
    public async Task<CommandOutcome> HandleAsync(
        Guid userId,
        RegisterPushSubscriptionRequest request,
        string? userAgent,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Endpoint) || string.IsNullOrWhiteSpace(request.P256dh) || string.IsNullOrWhiteSpace(request.Auth))
        {
            return (DomainFailure)ValidationFailure.ForField("endpoint", "Push subscription endpoint, p256dh, and auth keys are required.");
        }

        var existing = await repository.FindPushSubscriptionByEndpointAsync(userId, request.Endpoint.Trim(), cancellationToken);
        if (existing is null)
        {
            var created = PushSubscription.Create(userId, request.Endpoint, request.P256dh, request.Auth, userAgent, clock.UtcNow);
            await repository.AddPushSubscriptionAsync(created, cancellationToken);
            await repository.SaveChangesAsync(cancellationToken);
        }

        return Success.Value;
    }
}
