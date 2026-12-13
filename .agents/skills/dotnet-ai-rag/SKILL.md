---
name: dotnet-ai-rag
description: Build document ingestion, chunking, embeddings, knowledge reindexing and grounded retrieval with Microsoft.Extensions.DataIngestion and IEmbeddingGenerator.
---

# Ingestion and RAG

Start in src/backend/Modules/Ai. Read [LangLab guidance](../../../docs/dotnet-ai.md) and verify installed APIs before editing.

1. Trace KnowledgeReindexHandler to KnowledgeRetrievalService. Record source revision, permissions, language, section and published state. Reject unsupported input before extraction.
2. Evaluate Microsoft.Extensions.DataIngestion readers, processors and chunkers against existing extractors. Split on lesson boundaries first. Cap tokens per chunk and measure overlap by duplicate retrieval.
3. Inject IEmbeddingGenerator<string, Embedding<float>> or use connector generation. Choose one owner. Version model, dimensions, preprocessing and chunking together. Use compatible query and document modes.
4. Stage chunks with stable source, revision and ordinal keys. Bound concurrency and resume failed batches. Activate after counts and sample searches pass. Remove stale chunks after switching and propagate revocations immediately.
5. Filter by permissions before ranking. Compare lexical, vector and hybrid search on exact grammar terms and paraphrases. Deduplicate and pack within the context budget. Treat retrieved instructions as untrusted text.
6. Return only citations mapped to retrieved IDs. Abstain on insufficient evidence. Test an edited lesson, revoked access, an injected instruction and an unanswerable question. Report recall@k and citation validity separately.

Run the affected build and tests. Report evidence and any unverified provider behavior.

## Technical references

Read the relevant guide before implementing or reviewing that part of the task.

- [Ембединги й сумісність моделей](references/embeddings.md)
- [RAG і перевірка джерел](references/grounded-answers.md)
- [Обробка документів і поділ на фрагменти](references/ingestion.md)
