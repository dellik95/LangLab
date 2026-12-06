using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class Wave10RagWorkflowTests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow => now; }

    private sealed class InMemoryKnowledgeRepo : IKnowledgeRepository
    {
        public List<KnowledgeChunk> Chunks { get; } = [];
        public List<AgentWorkflowRun> Runs { get; } = [];

        public Task<IReadOnlyList<KnowledgeChunk>> GetActiveChunksByLessonAsync(Guid lessonId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<KnowledgeChunk>>(Chunks.Where(c => c.LessonId == lessonId && c.IsActive).ToArray());

        public Task<IReadOnlyList<KnowledgeChunk>> GetSearchableChunksAsync(string targetLanguage, bool includePremium, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<KnowledgeChunk>>(Chunks
                .Where(c => c.IsActive && c.TargetLanguage == targetLanguage && (includePremium || c.Visibility == "Public"))
                .ToArray());

        public Task AddChunksAsync(IEnumerable<KnowledgeChunk> chunks, CancellationToken ct = default)
        {
            Chunks.AddRange(chunks);
            return Task.CompletedTask;
        }

        public Task<KnowledgeIndexStatsDto> GetStatsAsync(CancellationToken ct = default) =>
            Task.FromResult(new KnowledgeIndexStatsDto(
                Chunks.Count(c => c.IsActive),
                Chunks.Count(c => !c.IsActive),
                Chunks.Where(c => c.IsActive).Select(c => c.LessonId).Distinct().Count(),
                Chunks.OrderByDescending(c => c.IndexedAtUtc).Select(c => (DateTimeOffset?)c.IndexedAtUtc).FirstOrDefault()));

        public Task AddWorkflowRunAsync(AgentWorkflowRun run, CancellationToken ct = default) { Runs.Add(run); return Task.CompletedTask; }
        public Task<IReadOnlyList<AgentWorkflowRun>> GetRecentWorkflowRunsAsync(Guid userId, int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AgentWorkflowRun>>(Runs.Where(r => r.UserId == userId).Take(limit).ToArray());
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task KnowledgeRetrieval_FindsExpectedSource_EnforcesVisibility_AndExcludesArchivedRevisions()
    {
        var repo = new InMemoryKnowledgeRepo();
        var svc = new KnowledgeRetrievalService(repo, new FixedClock(DateTimeOffset.UtcNow));

        var courseId = Guid.NewGuid();
        var publicLessonId = Guid.NewGuid();
        var premiumLessonId = Guid.NewGuid();
        var revId = Guid.NewGuid();

        await svc.UpsertLessonAsync(new KnowledgeIndexDocument(
            courseId, publicLessonId, revId, "es", "uk", "A1", "Public",
            "Ser vs Estar Basics",
            "Use ser for permanent identity and professions. Use estar for location and temporary emotions like estoy cansado."));

        await svc.UpsertLessonAsync(new KnowledgeIndexDocument(
            courseId, premiumLessonId, Guid.NewGuid(), "es", "uk", "B2", "Premium",
            "Subjunctive Advanced Triggers",
            "El subjuntivo is triggered by doubt, wishes, and emotions such as espero que vengas."));

        // Free user finds public Ser vs Estar with exact revisionId, does NOT see Premium subjunctive
        var hitsFree = await svc.SearchAsync("ser estar location", "es", includePremium: false);
        Assert.Single(hitsFree);
        Assert.Equal(publicLessonId, hitsFree[0].LessonId);
        Assert.Equal(revId, hitsFree[0].RevisionId);

        var hitsFreeSubj = await svc.SearchAsync("subjuntivo espero", "es", includePremium: false);
        Assert.Empty(hitsFreeSubj);

        // Premium user sees Premium chunk
        var hitsPremSubj = await svc.SearchAsync("subjuntivo espero", "es", includePremium: true);
        Assert.Single(hitsPremSubj);

        // Archiving lesson immediately excludes it from search (#56 [X07])
        await svc.ArchiveLessonAsync(publicLessonId);
        var hitsAfterArchive = await svc.SearchAsync("ser estar location", "es", includePremium: true);
        Assert.Empty(hitsAfterArchive);
    }
}
