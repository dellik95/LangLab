namespace LangLab.Billing.Application.Webhooks;

public enum ReconciliationResult
{
    Skipped,
    Deferred,
    Resolved,
    Review
}
