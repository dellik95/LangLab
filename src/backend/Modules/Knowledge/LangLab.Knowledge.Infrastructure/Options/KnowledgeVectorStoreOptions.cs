namespace LangLab.Knowledge.Infrastructure.Options;

/// <summary>
/// Pure storage configuration for Microsoft.Extensions.VectorData VectorStore (Knowledge).
/// Embedding generation is owned separately by IEmbeddingGenerator and passed into the store options.
/// </summary>
public sealed class KnowledgeVectorStoreOptions
{
    public const string SectionName = "Knowledge";

    /// <summary>Auto | CosmosNoSql | InMemory | None</summary>
    public string Provider { get; set; } = "Auto";
    public string? CosmosEndpoint { get; set; }
    public string DatabaseName { get; set; } = "langlab";
    public string CollectionName { get; set; } = "knowledge";
    public bool SyncCatalog { get; set; } = true;
    public TimeSpan SyncInterval { get; set; } = TimeSpan.FromMinutes(1);
    public bool RepairIndexDrift { get; set; }
}
