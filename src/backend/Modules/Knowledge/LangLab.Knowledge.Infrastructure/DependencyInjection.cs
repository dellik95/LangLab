using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Knowledge.Application;
using LangLab.Knowledge.Application.Features.Retrieval;
using LangLab.Knowledge.Contracts;
using LangLab.Knowledge.Domain.Constants;
using LangLab.Knowledge.Infrastructure.Options;
using LangLab.Knowledge.Infrastructure.Persistence;
using LangLab.Knowledge.Infrastructure.Retention;
using LangLab.Knowledge.Infrastructure.Retrieval;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Knowledge.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddKnowledgeModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddKnowledgeApplication();
        services.AddScoped<IKnowledgeSearchReader, KnowledgeSearchReader>();
        services.AddScoped<KnowledgeVectorDelivery>();
        services.AddScoped<IKnowledgeRepository, KnowledgeRepository>();
        services.AddScoped<IKnowledgeStatsReader, KnowledgeStatsReader>();
        services.AddScoped<IDataRetentionHandler, KnowledgeDataRetentionHandler>();

        var embeddings = configuration.GetSection("AI")["EmbeddingProvider"] ?? "Disabled";
        services.AddKnowledgeVectorStore(
            configuration.GetSection(KnowledgeVectorStoreOptions.SectionName),
            !embeddings.Equals("Disabled", StringComparison.OrdinalIgnoreCase));

        var connectionString = LangLabDbContextExtensions.ResolveConnectionString(configuration);
        services.AddDbContext<KnowledgeDbContext>((sp, options) =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable(KnowledgeSchema.MigrationsHistoryTable, KnowledgeSchema.Name))
            .AddLangLabInterceptors(sp));

        return services;
    }
}
