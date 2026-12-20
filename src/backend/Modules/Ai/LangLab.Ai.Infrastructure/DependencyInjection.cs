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
        services.AddScoped<LangLab.Ai.Contracts.IAiAnalyticsReader, LangLab.Ai.Infrastructure.Persistence.AiAnalyticsReader>();
        services.AddSingleton<ITranslationEndpointPolicy, TranslationEndpoints>();
        services.AddScoped<TranslationAuditDispatcher>();
        services.AddHostedService<TranslationAuditWorker>();
        services.AddScoped<ExerciseJobRecovery>();
        services.AddHostedService<ExerciseJobRecoveryWorker>();
        services.AddScoped<ITranslationAdministrationStore, TranslationAdministrationStore>();
        services.AddScoped<LangLab.Ai.Contracts.IAiOperations, LangLab.Ai.Infrastructure.Persistence.AiOperations>();
        services.AddAiApplication();

        var ai = configuration.GetSection(AiGatewayOptions.SectionName);
        services.AddOptions<AiGatewayOptions>()
            .Bind(ai)
            .Validate(o => o.Timeout >= 0 && o.Timeout <= TimeSpan.FromMilliseconds(uint.MaxValue - 1).TotalSeconds,
                "AI:Timeout must be a non-negative number of seconds supported by CancellationTokenSource.")
            .Validate(o => o.Retry.IsValid, "Invalid AI:Retry configuration.")
            .Validate(o => o.IsConfigured(o.Provider, embedding: false),
                "AI:Provider must select a configured Ollama, AzureAI, OpenAI or Mock chat provider.")
            .Validate(o => o.IsConfigured(o.EmbeddingProvider, embedding: true),
                "AI:EmbeddingProvider requires an endpoint, embedding model and dimensions, or None.")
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

        services.AddOptions<TranslationOptions>()
            .Bind(configuration.GetSection(TranslationOptions.SectionName))
            .Validate(o => o.CacheSeconds is >= 1 and <= 86400, "Translation:CacheSeconds must be between 1 and 86400.")
            .ValidateOnStart();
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
        // Only provider selection determines the service graph. Clients receive the validated options from DI.
        var embeddings = ai[nameof(AiGatewayOptions.EmbeddingProvider)] ?? AiGatewayOptions.Disabled;
        services.AddKnowledgeVectorStore(configuration.GetSection(KnowledgeVectorStoreOptions.SectionName),
            !embeddings.Equals(AiGatewayOptions.Disabled, StringComparison.OrdinalIgnoreCase));
        services.AddScoped<KnowledgeVectorDelivery>();
        services.AddScoped<IKnowledgeRepository, EfKnowledgeRepository>();
        services.AddScoped<IDataRetentionHandler, AiDataRetentionHandler>();
        services.AddSingleton<ILangLabAiToolRegistry, LangLabAiToolRegistry>();

        var provider = ai[nameof(AiGatewayOptions.Provider)] ?? AiGatewayOptions.MockProvider;
        var mock = provider.Equals(AiGatewayOptions.MockProvider, StringComparison.OrdinalIgnoreCase);
        services.AddSingleton(new AiProviderRegistration(!mock, mock));
        if (mock)
        {
            services.AddSingleton<IAiChatProvider, MockLlmProvider>();
        }
        else
        {
            services.AddSingleton<IChatClient>(sp =>
                AiClientRegistration.CreateChatClient(sp.GetRequiredService<IOptions<AiGatewayOptions>>()));
            services.AddScoped<IAiChatProvider, AgentFrameworkChatProvider>();
            services.AddScoped<ITranslationProvider, AiTranslationProvider>();
        }

        return services;
    }
}
