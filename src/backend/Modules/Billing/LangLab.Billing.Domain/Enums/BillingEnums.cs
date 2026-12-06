namespace LangLab.Billing.Domain.Enums;

public enum BillingCycle
{
    Monthly = 0,
    Annual = 1
}

public enum SubscriptionStatus
{
    Incomplete = 0,
    Active = 1,
    Trialing = 2,
    PastDue = 3,
    Canceled = 4,
    Refunded = 5
}

public enum InvoiceKind
{
    Invoice = 0,
    CreditNote = 1
}

public enum InvoiceStatus
{
    Paid = 0,
    Refunded = 1,
    Void = 2
}
