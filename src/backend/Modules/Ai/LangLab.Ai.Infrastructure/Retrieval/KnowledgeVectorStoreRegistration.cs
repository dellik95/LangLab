using System.Text.Json;
using Azure.Identity;
using CommunityToolkit.VectorData.AzureCosmosDB;
using CommunityToolkit.VectorData.InMemory;
using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Infrastructure.AgentFramework;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.VectorData;

namespace LangLab.Ai.Infrastructure.Retrieval;

internal static class KnowledgeVectorStoreRegistration
{
    internal static void AddKnowledgeVectorStore(this IServiceCollection services, IConfigurationSection section, bool embeddingsEnabled)
    {
        services.AddOptions<KnowledgeVectorStoreOptions>()
            .Bind(section)
            .PostConfigure(o =>
            {
                if (o.Provider.Equals("Auto", StringComparison.OrdinalIgnoreCase))
                    o.Provider = string.IsNullOrWhiteSpace(o.CosmosEndpoint) ? "InMemory" : "CosmosNoSql";
                if (o.Provider.Equals("InMemory", StringComparison.OrdinalIgnoreCase))
                    o.RepairIndexDrift = true;
            })
            .Validate(o => o.SyncInterval > TimeSpan.Zero, "Knowledge:SyncInterval must be positive.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.CollectionName), "Knowledge:CollectionName is required.")
            .Validate(o => o.Provider.ToUpperInvariant() is "NONE" or "INMEMORY" or "COSMOSNOSQL",
                "Unknown Knowledge:Provider.")
            .Validate(o => !o.Provider.Equals("CosmosNoSql", StringComparison.OrdinalIgnoreCase)
                || Uri.TryCreate(o.CosmosEndpoint, UriKind.Absolute, out _), "Knowledge:CosmosEndpoint is required.")
            .ValidateOnStart();

        services.AddHostedService<KnowledgeCatalogWorker>();
        if (!embeddingsEnabled || string.Equals(section[nameof(KnowledgeVectorStoreOptions.Provider)],
                "None", StringComparison.OrdinalIgnoreCase))
            return;

        services.AddSingleton(sp => AiClientRegistration.CreateEmbeddingGenerator(sp.GetRequiredService<IOptions<AiGatewayOptions>>()));
        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<KnowledgeVectorStoreOptions>>().Value;
            return new CosmosClient(options.CosmosEndpoint, new DefaultAzureCredential(), new CosmosClientOptions
            {
                UseSystemTextJsonSerializerWithOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
            });
        });
        services.AddSingleton<VectorStore>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<KnowledgeVectorStoreOptions>>().Value;
            var generator = sp.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>();
            if (options.Provider.Equals("CosmosNoSql", StringComparison.OrdinalIgnoreCase))
            {
                var database = sp.GetRequiredService<CosmosClient>().GetDatabase(options.DatabaseName);
                return new CosmosVectorStore(database, new CosmosVectorStoreOptions { EmbeddingGenerator = generator });
            }
            return new InMemoryVectorStore(new InMemoryVectorStoreOptions { EmbeddingGenerator = generator });
        });
        services.AddSingleton<IKnowledgeVectorIndex, VectorStoreKnowledgeIndex>();
        services.AddHostedService<KnowledgeVectorWorker>();
    }
}
