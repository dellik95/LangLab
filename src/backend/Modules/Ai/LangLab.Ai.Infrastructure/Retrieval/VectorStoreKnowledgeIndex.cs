using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.VectorData;

namespace LangLab.Ai.Infrastructure.Retrieval;

/// <summary>
/// Provider-agnostic <see cref="IKnowledgeVectorIndex"/> built strictly on <see cref="Microsoft.Extensions.VectorData.VectorStore"/>.
/// Works identically with Azure Cosmos DB for NoSQL (<c>CosmosVectorStore</c>) and local <c>InMemoryVectorStore</c>,
/// delegating embedding generation to the <c>IEmbeddingGenerator</c> configured on the store.
/// </summary>
public sealed class VectorStoreKnowledgeIndex(
    VectorStore store,
    KnowledgeVectorStoreOptions storeOptions,
    EmbeddingOptions embeddingOptions,
    ILogger<VectorStoreKnowledgeIndex> logger) : IKnowledgeVectorIndex
{
    private const int UpsertBatchSize = 32;

    private volatile bool _collectionEnsured;

    private readonly VectorStoreCollection<string, KnowledgeVectorRecord> _collection =
        store.GetCollection<string, KnowledgeVectorRecord>(
            string.IsNullOrWhiteSpace(storeOptions.CollectionName) ? "knowledge" : storeOptions.CollectionName.Trim(),
            BuildCollectionDefinition(
                ResolveDimensions(storeOptions, embeddingOptions),
                store.GetType().Name.Contains("Cosmos", StringComparison.OrdinalIgnoreCase)
                    ? IndexKind.QuantizedFlat
                    : IndexKind.Flat));

    public async Task<IReadOnlyList<KnowledgeChunk>> FindDriftAsync(IReadOnlyList<KnowledgeChunk> documents, CancellationToken ct)
    {
        if (documents.Count == 0) return [];
        if (!await _collection.CollectionExistsAsync(ct))
        {
            _collectionEnsured = false;
            return documents.Where(d => d.IsActive).ToArray();
        }

        return await CompareAsync(documents, ct);
    }

    private async Task<List<KnowledgeChunk>> CompareAsync(IReadOnlyList<KnowledgeChunk> documents, CancellationToken ct)
    {
        var changed = new List<KnowledgeChunk>();
        foreach (var document in documents)
        {
            var existing = await _collection.GetAsync(document.Id.ToString(), cancellationToken: ct);
            if (!document.IsActive)
            {
                if (existing != null) changed.Add(document);
                continue;
            }

            if (existing == null || existing.LessonId != document.LessonId.ToString()
                || existing.RevisionId != document.RevisionId.ToString()
                || existing.Visibility != document.Visibility || existing.Title != document.Title
                || !string.Equals(existing.Language, document.TargetLanguage, StringComparison.OrdinalIgnoreCase)
                || existing.ContentText != document.ContentText)
                changed.Add(document);
        }
        return changed;
    }

    public async Task EnsureAsync(IReadOnlyList<KnowledgeChunk> documents, CancellationToken ct)
    {
        if (documents.Count == 0) return;
        await EnsureCollectionInitializedAsync(ct);
        var missing = await CompareAsync(documents, ct);
        var toUpsert = missing.Where(c => c.IsActive).Select(MapRecord).ToList();

        for (var offset = 0; offset < toUpsert.Count; offset += UpsertBatchSize)
        {
            var batch = toUpsert.GetRange(offset, Math.Min(UpsertBatchSize, toUpsert.Count - offset));
            try
            {
                await _collection.UpsertAsync(batch, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "VectorStore batch upsert failed for {Count} chunk(s); retrying individually.", batch.Count);
                foreach (var record in batch)
                {
                    try
                    {
                        await _collection.UpsertAsync(record, ct);
                    }
                    catch (Exception itemEx) when (!ct.IsCancellationRequested)
                    {
                        logger.LogWarning(itemEx, "VectorStore upsert failed for knowledge chunk {ChunkId}.", record.Id);
                        throw;
                    }
                }
            }
        }
    }

    public async Task RemoveAsync(IReadOnlyList<KnowledgeChunk> documents, CancellationToken ct)
    {
        if (documents.Count == 0)
        {
            return;
        }

        await EnsureCollectionInitializedAsync(ct);

        var keys = documents.Select(d => d.Id.ToString()).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            await _collection.DeleteAsync(keys, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "VectorStore batch delete failed for {Count} key(s); retrying individually.", keys.Length);
            foreach (var key in keys)
            {
                try
                {
                    await _collection.DeleteAsync(key, ct);
                }
                catch (Exception itemEx) when (!ct.IsCancellationRequested)
                {
                    logger.LogWarning(itemEx, "VectorStore delete failed for key {ChunkId}.", key);
                    throw;
                }
            }
        }
    }

    public async Task<IReadOnlyList<Guid>> SearchAsync(
        string query,
        string language,
        bool premium,
        int limit,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        try
        {
            await EnsureCollectionInitializedAsync(ct);

            var normalizedLanguage = language.Trim().ToLowerInvariant();
            var options = new VectorSearchOptions<KnowledgeVectorRecord>
            {
                Filter = premium
                    ? r => r.Language == normalizedLanguage
                    : r => r.Language == normalizedLanguage && r.Visibility == "Public",
                IncludeVectors = false
            };

            var ids = new List<Guid>();
            var top = Math.Clamp(limit * 2, 1, 24);
            await foreach (var hit in _collection.SearchAsync(query.Trim(), top, options, ct))
            {
                if (Guid.TryParse(hit.Record.Id, out var id))
                {
                    ids.Add(id);
                }
            }

            return ids;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "VectorStore similarity search unavailable; falling back to lexical search.");
            return [];
        }
    }

    private async Task EnsureCollectionInitializedAsync(CancellationToken ct)
    {
        if (_collectionEnsured)
        {
            return;
        }

        // The store's create-if-absent operation is idempotent on every replica.
        await _collection.EnsureCollectionExistsAsync(ct);
        _collectionEnsured = true;
    }

    private static KnowledgeVectorRecord MapRecord(KnowledgeChunk document) => new()
    {
        Id = document.Id.ToString(),
        Language = document.TargetLanguage.Trim().ToLowerInvariant(),
        Visibility = document.Visibility,
        LessonId = document.LessonId.ToString(),
        RevisionId = document.RevisionId?.ToString() ?? string.Empty,
        Title = document.Title,
        ContentText = document.ContentText
    };

    private static int ResolveDimensions(KnowledgeVectorStoreOptions storeOptions, EmbeddingOptions embeddingOptions)
    {
        var configured = storeOptions.EmbeddingDimensions ?? embeddingOptions.Dimensions;
        return configured > 0 ? configured : 1536;
    }

    public static VectorStoreCollectionDefinition BuildCollectionDefinition(int dimensions, string indexKind = IndexKind.QuantizedFlat) => new()
    {
        Properties =
        [
            new VectorStoreKeyProperty(nameof(KnowledgeVectorRecord.Id), typeof(string))
            {
                StorageName = "id"
            },
            new VectorStoreDataProperty(nameof(KnowledgeVectorRecord.Language), typeof(string))
            {
                StorageName = "language",
                IsIndexed = true
            },
            new VectorStoreDataProperty(nameof(KnowledgeVectorRecord.Visibility), typeof(string))
            {
                StorageName = "visibility",
                IsIndexed = true
            },
            new VectorStoreDataProperty(nameof(KnowledgeVectorRecord.LessonId), typeof(string))
            {
                StorageName = "lessonId",
                IsIndexed = true
            },
            new VectorStoreDataProperty(nameof(KnowledgeVectorRecord.RevisionId), typeof(string))
            {
                StorageName = "revisionId",
                IsIndexed = true
            },
            new VectorStoreDataProperty(nameof(KnowledgeVectorRecord.Title), typeof(string))
            {
                StorageName = "title"
            },
            new VectorStoreDataProperty(nameof(KnowledgeVectorRecord.ContentText), typeof(string))
            {
                StorageName = "contentText"
            },
            new VectorStoreVectorProperty(nameof(KnowledgeVectorRecord.EmbeddingInput), typeof(string), dimensions)
            {
                StorageName = "embedding",
                DistanceFunction = DistanceFunction.CosineDistance,
                IndexKind = indexKind
            }
        ]
    };
}
