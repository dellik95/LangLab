using LangLab.Billing.Application.Features.Checkout.CreateCheckoutSession;
using LangLab.Billing.Application.Features.Checkout.GetBillingStatus;
using LangLab.Billing.Application.Features.Invoices.AdminIssueRefund;
using LangLab.Billing.Application.Features.Invoices.DownloadInvoicePdf;
using LangLab.Billing.Application.Features.Invoices.GetMyInvoices;
using LangLab.Billing.Application.Features.Payments;
using LangLab.Billing.Application.Features.Reporting.GetAdminOverview;
using LangLab.Billing.Application.Features.Reporting.GetPlans;
using LangLab.Billing.Application.Features.Subscriptions.CancelMySubscription;
using LangLab.Billing.Application.Features.Subscriptions.CreatePortalSession;
using LangLab.Billing.Application.Features.Subscriptions.GetMySubscription;
using LangLab.Billing.Application.Features.Subscriptions.ResumeMySubscription;
using LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Billing.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddBillingApplication(this IServiceCollection services)
    {
        services.AddScoped<PaymentSettlement>();
        services.AddScoped<GetBillingStatusQueryHandler>();
        services.AddScoped<CreateCheckoutSessionCommandHandler>();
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
