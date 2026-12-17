using LangLab.Billing.Application.Webhooks;
using LangLab.Billing.Application;
using LangLab.Billing.Application.Payments;
using LangLab.Billing.Infrastructure.Outbox;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Infrastructure.Gateways;
using LangLab.Billing.Infrastructure.Documents;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.Billing.Infrastructure.Retention;
using LangLab.Identity.Contracts.Privacy;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Billing.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBillingModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<LangLab.Billing.Contracts.IBillingAnalyticsReader, LangLab.Billing.Infrastructure.Persistence.BillingAnalyticsReader>();
        services.AddBillingApplication();
        services.AddSingleton(new TeamSalesContact(configuration["Billing:TeamContactEmail"] ?? "teams@langlab.eu"));
        services.AddSingleton<IInvoicePdfRenderer, InvoicePdfRenderer>();
        services.Configure<BillingOptions>(configuration.GetSection(BillingOptions.SectionName));
        services.AddHttpClient(StripePaymentGateway.ClientName).RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
        services.AddDbContext<BillingDbContext>((sp, options) =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(BillingSchema.MigrationsHistoryTable, BillingSchema.Name))
            .AddLangLabInterceptors(sp));

        services.AddScoped<IBillingRepository, EfBillingRepository>();
        services.AddScoped<IBillingAccountReader>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<IBillingReports>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<IInvoiceReader>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<ISubscriptionStore>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<ICheckoutLinkStore>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<ICheckoutStore>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<IPaymentStore>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<IBillingPlanDispatcher, BillingPlanDispatcher>();
        services.AddHostedService<BillingPlanWorker>();
        services.AddScoped<IDataRetentionHandler, BillingDataRetentionHandler>();

        var configured = new BillingOptions();
        configuration.GetSection(BillingOptions.SectionName).Bind(configured);
        var useStripe = string.Equals(configured.Provider, BillingProviders.Stripe, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(configured.Stripe.SecretKey)
            && !string.IsNullOrWhiteSpace(configured.Stripe.WebhookSecret);

        if (useStripe)
        {
            services.AddScoped<IPaymentGateway, StripePaymentGateway>();
            services.AddScoped<IStripeEventSource, StripePaymentGateway>();
            services.AddScoped<ReconcileStripeEventCommandHandler>();
            services.AddHostedService<WebhookReconciliationWorker>();
        }
        else
        {
            services.AddSingleton<IPaymentGateway, DisabledPaymentGateway>();
        }

        return services;
    }
}
