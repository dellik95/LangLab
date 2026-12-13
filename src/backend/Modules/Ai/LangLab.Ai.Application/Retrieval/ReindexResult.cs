using LangLab.Ai.Contracts;
using LangLab.Content.Contracts;

namespace LangLab.Ai.Application.Retrieval;

public sealed record ReindexResult(int IndexedLessons, int IndexedChunks, int ArchivedLessons);
