using LangLab.Billing.Application;
using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Infrastructure.Gateways;
using LangLab.Billing.Infrastructure.Persistence;
using LangLab.Billing.Infrastructure.Retention;
using LangLab.BuildingBlocks.Application.Privacy;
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
        services.AddBillingApplication();
        services.Configure<BillingOptions>(configuration.GetSection(BillingOptions.SectionName));
        services.AddHttpClient("StripeApi");

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? DatabaseConfiguration.DesignTimeConnectionString;

        services.AddDbContext<BillingDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(BillingSchema.MigrationsHistoryTable, BillingSchema.Name));
        });

        services.AddScoped<IBillingRepository, EfBillingRepository>();
        services.AddScoped<IDataRetentionHandler, BillingDataRetentionHandler>();

        var configured = new BillingOptions();
        configuration.GetSection(BillingOptions.SectionName).Bind(configured);
        var useStripe = string.Equals(configured.Provider, "Stripe", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(configured.Stripe.SecretKey);

        if (useStripe)
        {
            services.AddScoped<IPaymentGateway, StripePaymentGateway>();
        }
        else if (configured.AllowDevPayments)
        {
            services.AddSingleton<IPaymentGateway, DevPaymentGateway>();
        }
        else
        {
            services.AddSingleton<IPaymentGateway, DisabledPaymentGateway>();
        }

        return services;
    }
}
