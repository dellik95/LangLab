using LangLab.Ai.Application.Features.Workflows;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Persistence;

public sealed class WorkflowRunRepository(AiDbContext dbContext) : IWorkflowRunRepository
{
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

    public Task SaveChangesAsync(CancellationToken ct = default) => dbContext.SaveChangesAsync(ct);
}
