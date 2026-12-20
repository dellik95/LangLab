using LangLab.Ai.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Contracts;

namespace LangLab.Ai.Application.Retrieval;

public sealed class KnowledgeReindexHandler(ILessonIndexSource catalog, IKnowledgeRepository repository,
    IClock clock, ITokenCounter? tokenCounter = null)
{
    // SQL commits the revision and the pending work together. Provider outages never block the catalog.
    private readonly KnowledgeRevisionWriter writer = new(repository, clock, null, tokenCounter);
    private readonly KnowledgeCatalogScan scan = new(catalog, repository, tokenCounter);

    public async Task<ReindexResult> HandleAsync(CancellationToken ct)
    {
        var result = await scan.ReadAsync(ct);
        int lessons = result.CurrentLessons, chunks = result.CurrentChunks, archived = 0;
        foreach (var lessonId in result.Changes)
        {
            ct.ThrowIfCancellationRequested();
            var update = await writer.RefreshAsync(lessonId, catalog, ct);
            if (update.Archived) archived++;
            if (update.Chunks > 0) lessons++;
            chunks += update.Chunks;
        }
        return new(lessons, chunks, archived);
    }
}
