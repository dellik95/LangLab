using LangLab.Knowledge.Application.Features.Retrieval;
using LangLab.Knowledge.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.Knowledge.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddKnowledgeApplication(this IServiceCollection services)
    {
        services.AddScoped<KnowledgeReindexHandler>();
        services.AddScoped<KnowledgeCatalogScan>();
        services.AddScoped<KnowledgeDiagnostics>();
        services.AddScoped<KnowledgeRetrievalService>();
        services.AddScoped<IKnowledgeIndexSynchronizer>(sp => sp.GetRequiredService<KnowledgeRetrievalService>());
        services.AddScoped<IKnowledgeRetriever>(sp => sp.GetRequiredService<KnowledgeRetrievalService>());
        return services;
    }
}
