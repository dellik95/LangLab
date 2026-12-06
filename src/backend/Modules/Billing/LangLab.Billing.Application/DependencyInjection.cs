using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Billing.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddBillingApplication(this IServiceCollection services)
    {
        services.AddScoped<BillingHandler>();
        return services;
    }
}
