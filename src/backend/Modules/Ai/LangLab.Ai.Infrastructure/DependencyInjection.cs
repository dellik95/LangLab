using LangLab.Ai.Application.Admin;
using LangLab.Ai.Application.Speaking;
using LangLab.Ai.Application.StudyPlanner;
using LangLab.Ai.Application.Writing;
using LangLab.Ai.Application.Roleplay;
using LangLab.Ai.Application.ExerciseGenerator;
using LangLab.Ai.Application.Tutor;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Infrastructure.Translation;
using LangLab.Ai.Application;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.AgentFramework;
using LangLab.Ai.Infrastructure.Options;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Retention;
using LangLab.Ai.Infrastructure.Testing;
using LangLab.Identity.Contracts.Privacy;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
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
        services.AddScoped<TranslationAuditDispatcher>();
        services.AddHostedService<TranslationAuditWorker>();
        services.AddScoped<ITranslationAdministrationStore, TranslationAdministrationStore>();
        services.AddScoped<LangLab.Ai.Contracts.IAiOperations, LangLab.Ai.Infrastructure.Persistence.AiOperations>();
        services.AddAiApplication();

        services.Configure<AiGatewayOptions>(configuration.GetSection(AiGatewayOptions.SectionName));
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
        services.AddKnowledgeVectorIndex(configuration);
        services.AddScoped<IKnowledgeRepository, EfKnowledgeRepository>();
        services.AddScoped<IDataRetentionHandler, AiDataRetentionHandler>();
        services.AddSingleton<ILangLabAiToolRegistry, LangLabAiToolRegistry>();

        var configuredOptions = new AiGatewayOptions();
        configuration.GetSection(AiGatewayOptions.SectionName).Bind(configuredOptions);

        var useAzure = string.Equals(configuredOptions.Provider, "AzureOpenAI", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(configuredOptions.AzureOpenAi.Endpoint);

        if (useAzure || configuration.GetValue<bool>("Translation:AllowTestProvider"))
            services.AddScoped<ITranslationProvider, AiTranslationProvider>();

        if (useAzure)
        {
            services.AddSingleton<IAiChatProvider, AzureAgentFrameworkProvider>();
        }
        else
        {
            services.AddSingleton<IAiChatProvider, MockLlmProvider>();
        }

        return services;
    }
}
