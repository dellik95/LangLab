namespace LangLab.Billing.Application.Features.Webhooks.ReconcileStripeEvent;

public enum ReconciliationResult
{
    Skipped,
    Deferred,
    Resolved,
    Review
}
