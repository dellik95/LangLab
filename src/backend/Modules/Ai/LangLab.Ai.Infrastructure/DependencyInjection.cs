using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Ai.Application;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Admin;
using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Application.Roleplay;
using LangLab.Ai.Application.Speaking;
using LangLab.Ai.Application.StudyPlanner;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Application.Writing;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.AgentFramework;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Retention;
using LangLab.Ai.Infrastructure.Retrieval;
using LangLab.Ai.Infrastructure.Testing;
using LangLab.Ai.Infrastructure.Tokenization;
using LangLab.Ai.Infrastructure.Translation;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using Microsoft.EntityFrameworkCore;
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
        services.AddScoped<LangLab.Ai.Contracts.IAiAnalyticsReader, LangLab.Ai.Infrastructure.Persistence.AiAnalyticsReader>();
        services.AddSingleton<ITranslationEndpointPolicy, TranslationEndpoints>();
        services.AddScoped<TranslationAuditDispatcher>();
        services.AddHostedService<TranslationAuditWorker>();
        services.AddScoped<ExerciseJobRecovery>();
        services.AddHostedService<ExerciseJobRecoveryWorker>();
        services.AddScoped<ITranslationAdministrationStore, TranslationAdministrationStore>();
        services.AddScoped<LangLab.Ai.Contracts.IAiOperations, LangLab.Ai.Infrastructure.Persistence.AiOperations>();
        services.AddAiApplication();

        services.AddOptions<AiGatewayOptions>()
            .Bind(configuration.GetSection(AiGatewayOptions.SectionName))
            .Validate(o => o.DefaultMonthlyTokenLimit > 0 && o.UltraMonthlyTokenLimit > o.DefaultMonthlyTokenLimit &&
                o.TeamMonthlyTokenLimit > o.UltraMonthlyTokenLimit, "AI token limits must increase from Pro to Ultra to Team.")
            .ValidateOnStart();
        services.AddSingleton<IPlanTokenLimits>(sp => sp.GetRequiredService<IAiGatewayOptions>());
        services.AddSingleton<IAiGatewayOptions>(sp => sp.GetRequiredService<IOptions<AiGatewayOptions>>().Value);

        var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
        services.AddDbContext<AiDbContext>((sp, options) =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(AiSchema.MigrationsHistoryTable, AiSchema.Name))
            .AddLangLabInterceptors(sp));

        services.AddScoped<ITranslationStore, TranslationStore>();
        services.AddScoped<ITranslationProvider, AzureTranslationProvider>();
        services.AddSingleton<Google.Apis.Auth.OAuth2.ITokenAccess, GoogleTranslationToken>();
        services.AddScoped<ITranslationProvider, GoogleTranslationProvider>();
        services.AddHttpClient("translation").RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddScoped<IAiRepository, EfAiRepository>();
        services.AddScoped<IAdminAiRepository, EfAdminAiRepository>();
        services.AddScoped<IAiTutorRepository, EfAiTutorRepository>();
        services.AddScoped<IExerciseGeneratorRepository, EfExerciseGeneratorRepository>();
        services.AddScoped<IRoleplayRepository, EfRoleplayRepository>();
        services.AddScoped<IWritingReviewRepository, EfWritingReviewRepository>();
        services.AddScoped<IStudyPlanRepository, EfStudyPlanRepository>();
        services.AddScoped<ISpeechAttemptRepository, EfSpeechAttemptRepository>();
        services.AddScoped<IKnowledgeSearchReader, KnowledgeSearchReader>();
        services.AddSingleton<ITokenCounter, TiktokenTokenCounter>();
        services.AddSingleton<IAiModelResolver, AiModelResolver>();
        services.AddSingleton<AiRetryPolicy>();
        services.AddKnowledgeVectorStore(configuration);
        services.AddScoped<KnowledgeVectorDelivery>();
        services.AddHostedService<KnowledgeCatalogWorker>();
        if (services.Any(s => s.ServiceType == typeof(IKnowledgeVectorIndex)))
            services.AddHostedService<KnowledgeVectorWorker>();
        services.AddScoped<IKnowledgeRepository, EfKnowledgeRepository>();
        services.AddScoped<IDataRetentionHandler, AiDataRetentionHandler>();
        services.AddSingleton<ILangLabAiToolRegistry, LangLabAiToolRegistry>();

        var configuredOptions = new AiGatewayOptions();
        configuration.GetSection(AiGatewayOptions.SectionName).Bind(configuredOptions);

        var hasRealChatClient = AiClientRegistration.TryAddConfiguredChatClient(services, configuredOptions);

        var aiTranslationEnabled = hasRealChatClient || configuration.GetValue<bool>(AiProviderRegistration.AllowTestProviderKey);
        services.AddSingleton(new AiProviderRegistration(hasRealChatClient,
            string.Equals(configuredOptions.Provider, AiGatewayOptions.MockProvider, StringComparison.OrdinalIgnoreCase),
            aiTranslationEnabled));
        if (aiTranslationEnabled)
        {
            services.AddScoped<ITranslationProvider, AiTranslationProvider>();
        }

        if (hasRealChatClient)
        {
            services.AddSingleton<IAiChatProvider, AgentFrameworkChatProvider>();
        }
        else
        {
            services.AddSingleton<IAiChatProvider, MockLlmProvider>();
        }

        return services;
    }
}
