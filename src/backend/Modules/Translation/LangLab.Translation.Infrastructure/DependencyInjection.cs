using Google.Apis.Auth.OAuth2;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Translation.Application;
using LangLab.Translation.Application.Features.Translation;
using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Infrastructure.Health;
using LangLab.Translation.Infrastructure.Options;
using LangLab.Translation.Infrastructure.Persistence;
using LangLab.Translation.Infrastructure.Retention;
using LangLab.Translation.Infrastructure.Translation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LangLab.Translation.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddTranslationModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddTranslationApplication();

        var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
        services.AddDbContext<TranslationDbContext>((sp, options) =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(TranslationSchema.MigrationsHistoryTable, TranslationSchema.Name))
            .AddLangLabInterceptors(sp));

        services.AddOptionsWithValidateOnStart<TranslationOptions, ValidateTranslationOptions>()
            .Bind(configuration.GetSection(TranslationOptions.SectionName));
        services.AddSingleton<ITranslationExecutionOptions>(sp => sp.GetRequiredService<IOptions<TranslationOptions>>().Value);

        services.AddSingleton<ITranslationProviderPolicyStrategy, AzureTranslationEndpointPolicy>();
        services.AddSingleton<ITranslationProviderPolicyStrategy, GoogleTranslationEndpointPolicy>();
        services.AddSingleton<ITranslationEndpointPolicy>(sp =>
            new TranslationEndpoints(sp.GetServices<ITranslationProviderPolicyStrategy>()));
        services.AddScoped<TranslationAuditDispatcher>();
        services.AddHostedService<TranslationAuditWorker>();
        services.AddScoped<ITranslationAdministrationStore, TranslationAdministrationStore>();
        services.AddScoped<ITranslationOperations, TranslationOperationsService>();
        services.AddScoped<IModuleDependencyHealthProbe, TranslationDependencyHealthProbe>();
        services.AddScoped<TranslationAdmission>();
        services.AddScoped<ITranslationUsageReader>(sp => sp.GetRequiredService<TranslationAdmission>());
        services.AddScoped<IQuotaResourceChecker, TranslationCharacterQuotaChecker>();
        services.AddScoped<TranslationAttemptRecovery>();
        services.AddScoped<ITranslationStore, TranslationStore>();
        services.AddScoped<ITranslationProvider, AzureTranslationProvider>();
        services.AddSingleton<ITokenAccess, GoogleTranslationToken>();
        services.AddScoped<ITranslationProvider, GoogleTranslationProvider>();
        var aiProvider = configuration["AI:Provider"] ?? "Mock";
        if (!aiProvider.Equals("Mock", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<ITranslationProvider, AiTranslationProvider>();
        }
        services.AddHttpClient("translation").RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<IDataRetentionHandler, TranslationDataRetentionHandler>();

        return services;
    }
}
