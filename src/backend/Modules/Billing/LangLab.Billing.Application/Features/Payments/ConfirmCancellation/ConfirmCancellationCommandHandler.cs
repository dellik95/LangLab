using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace LangLab.Billing.Application.Features.Payments.ConfirmCancellation;

public sealed class ConfirmCancellationCommandHandler(IPaymentStore repository, IPaymentGateway gateway, IClock clock,
    ILogger<ConfirmCancellationCommandHandler> logger)
{
    public async Task HandleAsync(Guid id, CancellationToken ct)
    {
        var sub = await repository.FindSubscriptionByIdAsync(id, ct);
        var now = clock.UtcNow;
        if (sub?.CancellationRequestId is null || sub.NextCancellationAttemptUtc is not { } due || due > now) return;

        // Advance the due date before I/O. Only the optimistic winner contacts the gateway.
        sub.ScheduleCancellationRetry(now);
        if (!await repository.TrySaveSettlementAsync(ct)) return;
        var customer = await repository.FindCustomerByUserIdAsync(sub.UserId, ct);
        if (gateway.IsEnabled && sub.Provider == gateway.ProviderName && customer?.LinkedCustomerId(sub.Provider) is { } customerId &&
            await gateway.ConfirmDeletionCancellationAsync(sub.ExternalSubscriptionId, customerId, ct))
        {
            sub.CancelImmediately(now);
            await repository.TrySaveSettlementAsync(ct);
        }
        else
        {
            logger.LogWarning("Provider has not confirmed cancellation of subscription {Id} on attempt {Attempt}",
                id, sub.CancellationAttempts);
        }
    }
}
