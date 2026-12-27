using LangLab.Billing.Contracts;
using Microsoft.Extensions.Options;
using LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;
using LangLab.Billing.Application.Features.Webhooks.ReconcileStripeEvent;
using LangLab.Billing.Application;
using LangLab.Billing.Application.Features.Payments;
using LangLab.Billing.Application.Features.Payments.ConfirmCancellation;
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
        services.AddSingleton(sp => new TeamSalesContact(sp.GetRequiredService<IOptions<BillingOptions>>().Value.TeamContactEmail));
        services.AddSingleton<IInvoicePdfRenderer, InvoicePdfRenderer>();
        services.AddOptionsWithValidateOnStart<BillingOptions, ValidateBillingOptions>()
            .Bind(configuration.GetSection(BillingOptions.SectionName));
        services.AddOptionsWithValidateOnStart<TranslationLimits, ValidateTranslationLimits>()
            .Bind(configuration.GetSection(TranslationLimits.SectionName));
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<TranslationLimits>>().Value);
        services.AddOptionsWithValidateOnStart<PlanTokenLimits, ValidatePlanTokenLimits>()
            .Bind(configuration.GetSection(PlanTokenLimits.SectionName));
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<PlanTokenLimits>>().Value);
        services.AddHttpClient(StripePaymentGateway.ClientName).RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
        services.AddDbContext<BillingDbContext>((sp, options) =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(BillingSchema.MigrationsHistoryTable, BillingSchema.Name))
            .AddLangLabInterceptors(sp));

        services.AddScoped<IBillingRepository, BillingRepository>();
        services.AddScoped<IBillingAccountReader>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<IBillingReports>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<IInvoiceReader>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<ISubscriptionStore>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<ICheckoutLinkStore>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<ICheckoutStore>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<IPaymentStore>(sp => sp.GetRequiredService<IBillingRepository>());
        services.AddScoped<IBillingPlanDispatcher, BillingPlanDispatcher>();
        services.AddScoped<ConfirmCancellationCommandHandler>();
        services.AddHostedService<BillingPlanWorker>();
        services.AddScoped<IDataRetentionHandler, BillingDataRetentionHandler>();

        IPaymentProviderStrategy[] paymentStrategies =
        [
            new DisabledPaymentProviderStrategy(),
            new StripePaymentProviderStrategy()
        ];
        foreach (var strategy in paymentStrategies)
        {
            services.AddSingleton(strategy);
        }

        var paymentResolver = new PaymentProviderStrategyResolver(paymentStrategies);
        services.AddSingleton<IPaymentProviderStrategyResolver>(paymentResolver);

        var configuredProvider = configuration[$"{BillingOptions.SectionName}:{nameof(BillingOptions.Provider)}"];
        var activeStrategy = paymentResolver.TryResolve(configuredProvider)
            ?? paymentResolver.TryResolve(BillingOptions.Disabled)!;
        activeStrategy.RegisterServices(services);

        return services;
    }
}
