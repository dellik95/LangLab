namespace LangLab.Billing.Application;

public sealed record SubscriptionDto(
    Guid Id,
    string PlanCode,
    string BillingCycle,
    string Status,
    string Provider,
    DateTimeOffset CurrentPeriodStartUtc,
    DateTimeOffset CurrentPeriodEndUtc,
    DateTimeOffset? GracePeriodEndUtc,
    bool CancelAtPeriodEnd,
    DateTimeOffset? CanceledAtUtc,
    bool? PlanSyncPending = null,
    bool CancellationPending = false);

public sealed record PortalSessionDto(string Url, string Provider);
