using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Features.Workflows;

public interface IWorkflowRunRepository
{
    Task AddWorkflowRunAsync(AgentWorkflowRun run, CancellationToken ct = default);
    Task<IReadOnlyList<AgentWorkflowRun>> GetRecentWorkflowRunsAsync(Guid userId, int limit, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
