using LangLab.Ai.Application;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Admin;
using LangLab.Ai.Application.Features.ExerciseGenerator;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Features.Roleplay;
using LangLab.Ai.Application.Features.Speaking;
using LangLab.Ai.Application.Features.StudyPlanner;
using LangLab.Ai.Application.Features.Tutor;
using LangLab.Ai.Application.Features.Workflows;
using LangLab.Ai.Application.Features.Writing;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.AgentFramework;
using LangLab.Ai.Infrastructure.Health;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Providers;
using LangLab.Ai.Infrastructure.Providers.AzureAi;
using LangLab.Ai.Infrastructure.Providers.Ollama;
using LangLab.Ai.Infrastructure.Providers.OpenAi;
using LangLab.Ai.Infrastructure.Retention;
using LangLab.Ai.Infrastructure.Speaking;
using LangLab.Ai.Infrastructure.Testing;
using LangLab.Ai.Infrastructure.Tokenization;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LangLab.Ai.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAiModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<IAiAnalyticsReader, AiAnalyticsReader>();
        services.AddScoped<ExerciseJobRecovery>();
        services.AddHostedService<ExerciseJobRecoveryWorker>();
        services.AddScoped<IModuleDependencyHealthProbe, AiDependencyHealthProbe>();
        services.AddScoped<IQuotaResourceChecker, AiTokenQuotaChecker>();
        services.AddAiApplication();

        var ai = configuration.GetSection(AiGatewayOptions.SectionName);
        services.AddOptionsWithValidateOnStart<AiGatewayOptions, ValidateAiGatewayOptions>().Bind(ai);
        services.AddSingleton<IAiGatewayOptions>(sp => sp.GetRequiredService<IOptions<AiGatewayOptions>>().Value);
        services.AddScoped<IAiAvailabilityChecker, AiAvailabilityChecker>();
        RegisterDiscoveryHttpClient<OllamaAiProviderStrategy>(services);
        RegisterDiscoveryHttpClient<AzureAiProviderStrategy>(services);
        RegisterDiscoveryHttpClient<OpenAiProviderStrategy>(services);
        services.AddTransient<IAiProviderStrategy>(sp => sp.GetRequiredService<OllamaAiProviderStrategy>());
        services.AddTransient<IAiProviderStrategy>(sp => sp.GetRequiredService<AzureAiProviderStrategy>());
        services.AddTransient<IAiProviderStrategy>(sp => sp.GetRequiredService<OpenAiProviderStrategy>());
        services.AddTransient<IAiProviderStrategyResolver, AiProviderStrategyResolver>();
        services.AddScoped<IAiRuntimeCatalog, AiRuntimeCatalog>();
        RegisterModelManagerHttpClient<IOllamaModelManager, OllamaModelManager>(services);
        RegisterModelManagerHttpClient<IAzureAiModelManager, AzureAiModelManager>(services);
        services.AddScoped<IAiModelManager, AiModelManager>();

        var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
        services.AddDbContext<AiDbContext>((sp, options) =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name))
            .AddLangLabInterceptors(sp));

        services.AddScoped<IAiRepository, AiRepository>();
        services.AddScoped<IAdminAiRepository, AdminAiRepository>();
        services.AddScoped<IAiTutorRepository, AiTutorRepository>();
        services.AddScoped<IExerciseGeneratorRepository, ExerciseGeneratorRepository>();
        services.AddScoped<IRoleplayRepository, RoleplayRepository>();
        services.AddScoped<IWritingReviewRepository, WritingReviewRepository>();
        services.AddScoped<IStudyPlanRepository, StudyPlanRepository>();
        services.AddOptionsWithValidateOnStart<SpeechAnalysisOptions, ValidateSpeechAnalysisOptions>()
            .Bind(configuration.GetSection(SpeechAnalysisOptions.SectionName));
        services.AddHttpClient<ISpeechAnalyzer, LocalSpeechAnalyzer>(client => client.Timeout = Timeout.InfiniteTimeSpan)
            .RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseProxy = false
            });
        services.AddScoped<ISpeechAttemptRepository, SpeechAttemptRepository>();
        services.AddScoped<IWorkflowRunRepository, WorkflowRunRepository>();
        services.AddSingleton<ITokenCounter, TiktokenTokenCounter>();
        services.AddSingleton<AiRetryPolicy>();
        services.AddSingleton<IStructuredOutputStrategy, NativeJsonSchemaOutputStrategy>();
        services.AddSingleton<IStructuredOutputStrategy, JsonObjectOutputStrategy>();
        services.AddSingleton<IStructuredOutputStrategy, TypedResponseOutputStrategy>();
        services.AddSingleton<IStructuredOutputStrategyResolver, StructuredOutputStrategyResolver>();

        var embeddings = ai[nameof(AiGatewayOptions.EmbeddingProvider)] ?? AiGatewayOptions.Disabled;
        var embeddingsEnabled = !embeddings.Equals(AiGatewayOptions.Disabled, StringComparison.OrdinalIgnoreCase);
        services.AddSingleton(sp =>
        {
            var opts = sp.GetRequiredService<IOptions<AiGatewayOptions>>().Value;
            return new AiEmbeddingSettings(embeddingsEnabled, opts.Embeddings?.EmbeddingDimensions ?? 1536);
        });
        if (embeddingsEnabled)
        {
            services.AddSingleton(sp => AiClientRegistration.CreateEmbeddingGenerator(
                sp.GetRequiredService<IOptions<AiGatewayOptions>>(),
                sp.GetRequiredService<IAiProviderStrategyResolver>()));
        }

        services.AddScoped<IDataRetentionHandler, AiDataRetentionHandler>();
        services.AddSingleton<ILangLabAiToolRegistry, LangLabAiToolRegistry>();

        var provider = ai[nameof(AiGatewayOptions.Provider)] ?? AiGatewayOptions.MockProvider;
        var mock = provider.Equals(AiGatewayOptions.MockProvider, StringComparison.OrdinalIgnoreCase);
        services.AddSingleton(new AiProviderRegistration(!mock, mock));
        services.AddSingleton(new AiChatStatus(!mock, mock));
        if (mock)
        {
            services.AddSingleton<IAiChatProvider, MockLlmProvider>();
        }
        else
        {
            services.AddSingleton<IChatClient>(sp =>
                AiClientRegistration.CreateChatClient(
                    sp.GetRequiredService<IOptions<AiGatewayOptions>>(),
                    sp.GetRequiredService<IAiProviderStrategyResolver>()));
            services.AddScoped<IAiChatProvider, AgentFrameworkChatProvider>();
        }

        return services;
    }

    private static void RegisterDiscoveryHttpClient<TStrategy>(IServiceCollection services)
        where TStrategy : class, IAiProviderStrategy
    {
        services.AddHttpClient<TStrategy>(client =>
                client.Timeout = TimeSpan.FromSeconds(AiProviderTransport.DiscoveryProbeTimeoutSeconds + 2))
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseProxy = false
            });
    }

    private static void RegisterModelManagerHttpClient<TInterface, TImplementation>(IServiceCollection services)
        where TInterface : class
        where TImplementation : class, TInterface
    {
        services.AddHttpClient<TInterface, TImplementation>(client =>
                client.Timeout = TimeSpan.FromMinutes(AiModelManagementLimits.ModelOperationTimeoutMinutes))
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseProxy = false
            });
    }
}
