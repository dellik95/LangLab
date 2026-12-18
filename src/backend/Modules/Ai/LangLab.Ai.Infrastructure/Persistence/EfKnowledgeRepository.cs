using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class EfKnowledgeRepository(AiDbContext dbContext) : IKnowledgeRepository
{
    public async Task<IReadOnlyList<KnowledgeChunk>> ReadActiveAsync(Guid[] lessons, CancellationToken ct) =>
        await dbContext.KnowledgeChunks.AsNoTracking().Where(c => c.IsActive && lessons.Contains(c.LessonId))
            .ToArrayAsync(ct);

    public async Task<IReadOnlyList<KnowledgeChunk>> ReadVectorPageAsync(Guid? after, int limit, CancellationToken ct) =>
        await dbContext.KnowledgeChunks.AsNoTracking()
            .Where(c => after == null || c.Id.CompareTo(after.GetValueOrDefault()) > 0)
            .OrderBy(c => c.Id).Take(limit).ToArrayAsync(ct);

    public Task<int> PendingVectorCountAsync(CancellationToken ct) =>
        dbContext.KnowledgeChunks.CountAsync(c => !c.VectorSynced, ct);

    public async Task<IReadOnlyList<KnowledgeChunk>> GetPendingVectorsAsync(Guid? lessonId, Guid? after, int limit, CancellationToken ct) =>
        await dbContext.KnowledgeChunks.Where(c => !c.VectorSynced && (lessonId == null || c.LessonId == lessonId)
            && (after == null || c.Id.CompareTo(after.GetValueOrDefault()) > 0))
            .OrderBy(c => c.Id).Take(limit).ToArrayAsync(ct);

    public async Task<IReadOnlyList<KnowledgeChunk>> GetDeliveredPageAsync(Guid? after, int limit, CancellationToken ct) =>
        await dbContext.KnowledgeChunks.AsNoTracking().Where(c => c.VectorSynced
            && (after == null || c.Id.CompareTo(after.GetValueOrDefault()) > 0))
            .OrderBy(c => c.Id).Take(limit).ToArrayAsync(ct);

    public Task<HashSet<Guid>> ActiveLessonIdsAsync(CancellationToken ct) =>
        dbContext.KnowledgeChunks.Where(c => c.IsActive).Select(c => c.LessonId).Distinct().ToHashSetAsync(ct);

    public async Task<IReadOnlyList<KnowledgeChunk>> GetActiveChunksByLessonAsync(Guid lessonId, CancellationToken ct = default) =>
        await dbContext.KnowledgeChunks.Where(c => c.LessonId == lessonId && c.IsActive).ToListAsync(ct);

    public Task AddChunksAsync(IEnumerable<KnowledgeChunk> chunks, CancellationToken ct = default)
    {
        dbContext.KnowledgeChunks.AddRange(chunks);
        return Task.CompletedTask;
    }

    public async Task<KnowledgeIndexStatsDto> GetStatsAsync(CancellationToken ct = default)
    {
        var active = await dbContext.KnowledgeChunks.AsNoTracking().CountAsync(c => c.IsActive, ct);
        var inactive = await dbContext.KnowledgeChunks.AsNoTracking().CountAsync(c => !c.IsActive, ct);
        var lessons = await dbContext.KnowledgeChunks.AsNoTracking()
            .Where(c => c.IsActive)
            .Select(c => c.LessonId)
            .Distinct()
            .CountAsync(ct);
        var last = await dbContext.KnowledgeChunks.AsNoTracking()
            .OrderByDescending(c => c.IndexedAtUtc)
            .Select(c => (DateTimeOffset?)c.IndexedAtUtc)
            .FirstOrDefaultAsync(ct);

        return new KnowledgeIndexStatsDto(active, inactive, lessons, last);
    }

    public Task AddWorkflowRunAsync(AgentWorkflowRun run, CancellationToken ct = default)
    {
        dbContext.AgentWorkflowRuns.Add(run);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<AgentWorkflowRun>> GetRecentWorkflowRunsAsync(Guid userId, int limit, CancellationToken ct = default) =>
        await dbContext.AgentWorkflowRuns.AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(Math.Clamp(limit, 1, 25))
            .ToListAsync(ct);

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql &&
            SqlServerErrors.IsUniqueViolation(sql.Number) && ex.Entries.Any(e => e.Entity is KnowledgeChunk))
        {
            // The first insert has no previous IsActive token to check. Its unique position is the guard.
            throw new DbUpdateConcurrencyException("Another writer indexed this lesson.", ex);
        }
    }
}
