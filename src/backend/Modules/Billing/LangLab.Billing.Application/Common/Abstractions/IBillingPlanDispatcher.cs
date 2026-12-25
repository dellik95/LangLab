namespace LangLab.Billing.Application.Features.Payments;

public interface IBillingPlanDispatcher
{
    // Called only after the local settlement commit. False leaves delivery to the worker.
    Task<bool> TryDeliverAsync(Guid messageId, CancellationToken cancellationToken);
}
