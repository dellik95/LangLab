namespace LangLab.Ai.Infrastructure.Options;

/// <summary>
/// Provider-agnostic embedding generator configuration (Ai:Embeddings).
/// Decoupled from VectorStore storage so any embedding provider (AzureOpenAI, OpenAiCompatible/Ollama, etc.)
/// can be injected into any Microsoft.Extensions.VectorData store (CosmosNoSql, InMemory, etc.).
/// </summary>
public sealed class EmbeddingOptions
{
    public const string SectionName = "Ai:Embeddings";

    /// <summary>Auto | AzureOpenAI | OpenAiCompatible | None</summary>
    public string Provider { get; set; } = "Auto";
    public string? Endpoint { get; set; }
    public string? Model { get; set; }
    public string? ApiKey { get; set; }
    public int Dimensions { get; set; } = 1536;
}
