using LangLab.Knowledge.Contracts;
using LangLab.Content.Contracts;

namespace LangLab.Knowledge.Application.Features.Retrieval;

public sealed record ReindexResult(int IndexedLessons, int IndexedChunks, int ArchivedLessons);
