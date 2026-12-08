using System.ClientModel;
using System.Text.Json.Serialization;
using Azure.AI.OpenAI;
using Azure.Identity;
using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Domain.Entities;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.VectorData;
using Microsoft.SemanticKernel.Connectors.CosmosNoSql;
using OpenAI.Embeddings;

namespace LangLab.Ai.Infrastructure;

internal sealed class KnowledgeVectorRecord
{
    [VectorStoreKey, JsonPropertyName("id")] public string Id { get; set; } = "";
    [VectorStoreData(IsIndexed = true), JsonPropertyName("language")] public string Language { get; set; } = "";
    [VectorStoreData(IsIndexed = true), JsonPropertyName("visibility")] public string Visibility { get; set; } = "";
    [VectorStoreVector(1536), JsonPropertyName("embedding")] public ReadOnlyMemory<float> Embedding { get; set; }
}

internal sealed class CosmosKnowledgeVectorIndex(VectorStore store, EmbeddingClient embeddings,
    ILogger<CosmosKnowledgeVectorIndex> logger) : IKnowledgeVectorIndex
{
    private readonly VectorStoreCollection<string, KnowledgeVectorRecord> chunks =
        store.GetCollection<string, KnowledgeVectorRecord>("knowledge");

    public async Task EnsureAsync(IReadOnlyList<KnowledgeChunk> documents, CancellationToken ct)
    {
        foreach (var document in documents)
        {
            var id = document.Id.ToString();
            if (await chunks.GetAsync(id, cancellationToken: ct) is not null) continue;
            var vector = await embeddings.GenerateEmbeddingAsync(document.Title + "\n" + document.ContentText, cancellationToken: ct);
            await chunks.UpsertAsync(new KnowledgeVectorRecord { Id = id, Language = document.TargetLanguage,
                Visibility = document.Visibility, Embedding = vector.Value.ToFloats() }, cancellationToken: ct);
        }
    }

    public async Task RemoveAsync(IReadOnlyList<KnowledgeChunk> documents, CancellationToken ct)
    {
        foreach (var document in documents)
            await chunks.DeleteAsync(document.Id.ToString(), cancellationToken: ct);
    }

    public async Task<IReadOnlyList<Guid>> SearchAsync(string query, string language, bool premium, int limit, CancellationToken ct)
    {
        try
        {
            var vector = await embeddings.GenerateEmbeddingAsync(query, cancellationToken: ct);
            var options = new VectorSearchOptions<KnowledgeVectorRecord> {
                Filter = premium ? r => r.Language == language : r => r.Language == language && r.Visibility == "Public"
            };
            var ids = new List<Guid>();
            await foreach (var hit in chunks.SearchAsync(vector.Value.ToFloats(), limit * 2, options, ct))
                ids.Add(Guid.Parse(hit.Record.Id));
            return ids;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Vector search unavailable. Using lesson full-text search.");
            return [];
        }
    }
}

internal static class KnowledgeVectorRegistration
{
    internal static void AddKnowledgeVectorIndex(this IServiceCollection services, IConfiguration config)
    {
        if (config["Knowledge:CosmosEndpoint"] is not { Length: > 0 } endpoint) return;
        var deployment = config["Knowledge:EmbeddingDeployment"] ?? throw new InvalidOperationException("Missing embedding deployment.");
        services.AddSingleton(_ => new CosmosClient(endpoint, new DefaultAzureCredential(), new CosmosClientOptions {
            UseSystemTextJsonSerializerWithOptions = new System.Text.Json.JsonSerializerOptions()
        }));
        services.AddSingleton<VectorStore>(sp => new CosmosNoSqlVectorStore(sp.GetRequiredService<CosmosClient>().GetDatabase("langlab")));
        services.AddSingleton(_ =>
        {
            var uri = new Uri(config["Ai:AzureOpenAI:Endpoint"] ?? throw new InvalidOperationException("Missing embedding endpoint."));
            var client = config["Ai:AzureOpenAI:ApiKey"] is { Length: > 0 } key
                ? new AzureOpenAIClient(uri, new ApiKeyCredential(key))
                : new AzureOpenAIClient(uri, new DefaultAzureCredential());
            return client.GetEmbeddingClient(deployment);
        });
        services.AddSingleton<IKnowledgeVectorIndex, CosmosKnowledgeVectorIndex>();
    }
}
