using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Speech.Application;
using LangLab.Speech.Application.Features.Synthesis;
using LangLab.Speech.Domain.Constants;
using LangLab.Speech.Infrastructure.Health;
using LangLab.Speech.Infrastructure.Persistence;
using LangLab.Speech.Infrastructure.Providers;
using LangLab.Speech.Infrastructure.Retention;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LangLab.Speech.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddSpeechModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptionsWithValidateOnStart<SpeechOptions, ValidateSpeechOptions>()
            .Bind(configuration.GetSection(SpeechOptions.SectionName))
            .Configure(options =>
            {
                options.BlobConnectionString = configuration.GetConnectionString("SpeechBlobs");
                options.StorageAccountName = configuration["Storage:AccountName"];
            });
        services.AddHttpClient(SpeechAudioProvider.HttpClientName, (sp, client) =>
            client.Timeout = TimeSpan.FromSeconds(sp.GetRequiredService<IOptions<SpeechOptions>>().Value.TimeoutSeconds));
        services.AddSingleton<ISpeechAvailabilityCache, SpeechAvailabilityCache>();
        services.AddSingleton<ISpeechProviderStrategy, DisabledSpeechProviderStrategy>();
        services.AddSingleton<ISpeechProviderStrategy, OpenAiCompatibleSpeechProviderStrategy>();
        services.AddSingleton<ISpeechProviderStrategy, AzureSpeechProviderStrategy>();
        services.AddSingleton<ISpeechProviderStrategyResolver, SpeechProviderStrategyResolver>();
        services.AddScoped<ISpeechAudioProvider>(sp =>
            new SpeechAudioProvider(sp.GetRequiredService<ISpeechProviderStrategyResolver>()));
        services.AddSingleton<ISpeechBlobStore, AzureSpeechBlobStore>();
        services.AddScoped<ISpeechAudioCacheStore, SpeechAudioCacheStore>();
        services.AddScoped<IModuleDependencyHealthProbe>(sp =>
            new SpeechDependencyHealthProbe(
                sp.GetRequiredService<IOptions<SpeechOptions>>(),
                sp.GetRequiredService<ISpeechProviderStrategyResolver>()));
        services.AddScoped<IDataRetentionHandler, SpeechDataRetentionHandler>();
        services.AddSpeechApplication();

        var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
        services.AddDbContext<SpeechDbContext>((sp, options) =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(SpeechSchema.MigrationsHistoryTable, SpeechSchema.Name))
            .AddLangLabInterceptors(sp));

        return services;
    }
}
