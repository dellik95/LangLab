namespace LangLab.Billing.Application.Common;

public static class BillingRoutes
{
    public const string PlansRoute = "/api/billing/plans";
    public const string StatusRoute = "/api/billing/status";
    public const string CheckoutRoute = "/api/billing/checkout";
    public const string PortalRoute = "/api/billing/portal";
    public const string WebhooksRoute = "/api/billing/webhooks/{provider}";
    public const string MySubscriptionRoute = "/api/me/subscription";
    public const string MySubscriptionCancelRoute = "/api/me/subscription/cancel";
    public const string MySubscriptionResumeRoute = "/api/me/subscription/resume";
    public const string MyInvoicesRoute = "/api/me/invoices";
    public const string MyInvoicePdfRoute = "/api/me/invoices/{id:guid}/pdf";
    public const string AdminBillingOverviewRoute = "/api/admin/billing/overview";
    public const string AdminBillingRefundRoute = "/api/admin/billing/invoices/{id:guid}/refund";
}
