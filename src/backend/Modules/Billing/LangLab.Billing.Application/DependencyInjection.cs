using LangLab.Billing.Application.Payments;
using LangLab.Billing.Application.Checkout;
using LangLab.Billing.Application.Webhooks;
using LangLab.Billing.Application.Subscriptions;
using LangLab.Billing.Application.Invoices;
using LangLab.Billing.Application.Reporting;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Billing.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddBillingApplication(this IServiceCollection services)
    {
        services.AddScoped<PaymentSettlement>();
        services.AddScoped<GetBillingStatusQueryHandler>();
        services.AddScoped<CreateCheckoutSessionCommandHandler>();
        services.AddScoped<CompleteDevCheckoutCommandHandler>();
        services.AddScoped<PaymentWebhookHandler>();
        services.AddScoped<GetMySubscriptionQueryHandler>();
        services.AddScoped<CancelMySubscriptionCommandHandler>();
        services.AddScoped<ResumeMySubscriptionCommandHandler>();
        services.AddScoped<CreatePortalSessionCommandHandler>();
        services.AddScoped<GetMyInvoicesQueryHandler>();
        services.AddScoped<DownloadInvoicePdfQueryHandler>();
        services.AddScoped<AdminIssueRefundCommandHandler>();
        services.AddScoped<GetPlansQueryHandler>();
        services.AddScoped<GetAdminOverviewQueryHandler>();
        return services;
    }
}
