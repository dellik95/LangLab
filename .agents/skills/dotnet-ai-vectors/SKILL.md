---
name: dotnet-ai-vectors
description: Design or migrate Microsoft.Extensions.VectorData records, collections, CRUD, filters and similarity search for Cosmos or other connectors.
---

# Vector store lifecycle

Start in src/backend/Modules/Ai. Read [LangLab guidance](../../../docs/dotnet-ai.md) and verify installed APIs before editing.

1. Read IKnowledgeRepository and both KnowledgeVectorIndex adapters. Check whether the installed connector supports the key type, partitioning, filter operators, dimensions, distance and index type. Retain a native adapter when required features are missing.
2. Map a storage DTO with one [VectorStoreKey], [VectorStoreData(IsIndexed = true)] on scope fields and [VectorStoreVector(Dimensions)] on ReadOnlyMemory<float>. Use a VectorStoreCollectionDefinition for runtime mappings. Verify actual embedding length before writing.
3. Resolve GetCollection<TKey,TRecord> from VectorStore. Run EnsureCollectionExistsAsync during provisioning. Compare schema separately. Rebuild into a versioned collection on incompatible changes and retain the prior mapping for rollback.
4. UpsertAsync with deterministic keys. Verify GetAsync by key, update the same key and verify replacement. Exercise DeleteAsync and missing keys. Retry only failed items in partial batches.
5. SearchAsync with bounded top and VectorSearchOptions<TRecord>.Filter based on authorized scope. Select VectorProperty for multiple vectors. Use text input only with a configured generator. Consume with await foreach and cancellation. Omit vectors from results unless needed.
6. Test against the target database. Insert a closer forbidden record and a weaker allowed one, request top 1 and require the allowed key. Check empty results and metric direction before setting thresholds.

Run the affected build and tests. Report evidence and any unverified provider behavior.

## Technical references

Read the relevant guide before implementing or reviewing that part of the task.

- [Колекції, запис і міграції](references/collection-lifecycle.md)
- [Модель запису Microsoft.Extensions.VectorData](references/record-schema.md)
- [Пошук за близькістю й фільтрація](references/similarity-search.md)
