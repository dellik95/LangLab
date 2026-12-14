namespace LangLab.Identity.Contracts;

// A complete billing decision for one user. Revisions are scoped to that user, not to
// a subscription, so a late cancellation of an older agreement cannot undo a new grant.
public sealed record BillingPlanUpdate(
    Guid MessageId,
    Guid UserId,
    Guid ChangedSubscriptionId,
    long Revision,
    string PlanCode);

public enum BillingPlanResult { Applied, AlreadyHandled, Superseded, UserUnavailable }

public interface IUserBillingPlanSync
{
    Task<BillingPlanResult> ApplyAsync(BillingPlanUpdate update, CancellationToken cancellationToken = default);
}
