using System.Text.Json.Serialization;
using Microsoft.Extensions.VectorData;

namespace LangLab.Knowledge.Infrastructure.Retrieval;

/// <summary>
/// Microsoft.Extensions.VectorData storage record for LangLab knowledge chunks.
/// The vector property (<see cref="EmbeddingInput"/>) is a string mapped via a runtime
/// <see cref="VectorStoreCollectionDefinition"/> (StorageName = "embedding", dynamic Dimensions)
/// so the configured <see cref="Microsoft.Extensions.AI.IEmbeddingGenerator{TInput, TEmbedding}"/>
/// attached to the <see cref="VectorStore"/> generates embeddings automatically on upsert and search.
/// </summary>
public sealed class KnowledgeVectorRecord
{
    [VectorStoreKey(StorageName = "id")]
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [VectorStoreData(IsIndexed = true, StorageName = "language")]
    [JsonPropertyName("language")]
    public string Language { get; set; } = string.Empty;

    [VectorStoreData(IsIndexed = true, StorageName = "visibility")]
    [JsonPropertyName("visibility")]
    public string Visibility { get; set; } = string.Empty;

    [VectorStoreData(IsIndexed = true, StorageName = "lessonId")]
    [JsonPropertyName("lessonId")]
    public string LessonId { get; set; } = string.Empty;

    [VectorStoreData(IsIndexed = true, StorageName = "revisionId")]
    [JsonPropertyName("revisionId")]
    public string RevisionId { get; set; } = string.Empty;

    [VectorStoreData(StorageName = "title")]
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [VectorStoreData(StorageName = "contentText")]
    [JsonPropertyName("contentText")]
    public string ContentText { get; set; } = string.Empty;

    /// <summary>
    /// Transient text input consumed by the VectorStore's configured IEmbeddingGenerator during UpsertAsync.
    /// Mapped as the vector property ("embedding") via VectorStoreCollectionDefinition so dimensions stay runtime-configurable.
    /// </summary>
    [JsonIgnore]
    public string EmbeddingInput => string.IsNullOrWhiteSpace(Title) ? ContentText : $"{Title}\n{ContentText}";
}
