using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Infrastructure.Constants;
using LangLab.BuildingBlocks.Infrastructure.Localization;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Runtime;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace LangLab.BuildingBlocks.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddBuildingBlocksInfrastructure(
        this IServiceCollection services,
        string serviceName = InfrastructureDefaults.ServiceName,
        bool configureOpenTelemetry = true)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<ILocalizationService, JsonResourceLocalizationService>();
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        services.AddScoped<ScopedUserSessionAccessor>();
        services.AddScoped<IUserSessionAccessor>(sp => sp.GetRequiredService<ScopedUserSessionAccessor>());
        services.AddScoped<IUserSessionContextInitializer>(sp => sp.GetRequiredService<ScopedUserSessionAccessor>());

        services.AddScoped<IFeatureAccessRule, SubscriptionEntitlementRule>();
        services.AddScoped<IFeatureAccessRule, QuotaBudgetRule>();
        services.AddScoped<IFeatureAccessPipeline, FeatureAccessPipeline>();

        services.AddScoped<AuditingSaveChangesInterceptor>();
        services.AddScoped<SoftDeleteSaveChangesInterceptor>();
        services.AddScoped<DomainEventsAndOutboxInterceptor>();
        services.AddSingleton<SlowQueryDbCommandInterceptor>();

        services.AddHybridCache();

        if (configureOpenTelemetry)
        {
            services.AddOpenTelemetry()
                .ConfigureResource(resource => resource.AddService(serviceName))
                .WithTracing(tracing => tracing
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation())
                .WithMetrics(metrics => metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation());
        }

        return services;
    }
}
