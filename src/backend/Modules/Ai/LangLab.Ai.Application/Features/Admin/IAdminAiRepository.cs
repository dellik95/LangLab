using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Features.Admin;

public interface IAdminAiRepository
{
    Task<IReadOnlyList<AgentVersion>> GetAllAgentVersionsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AgentVersion>> GetAgentVersionsByKeyAsync(string agentKey, bool track = false, CancellationToken cancellationToken = default);
    Task<AgentVersion?> FindAgentVersionByIdAsync(Guid versionId, CancellationToken cancellationToken = default);
    Task AddAgentVersionAsync(AgentVersion version, CancellationToken cancellationToken = default);
    Task AddEvalRunAsync(AgentEvalRun evalRun, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AgentEvalRun>> GetEvalRunsByAgentKeyAsync(string agentKey, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AgentEvalRun>> GetEvalRunsForVersionAsync(Guid versionId, int limit, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AiExecutionLog>> GetExecutionLogsSinceAsync(
        DateTimeOffset fromUtc,
        string? agentKey,
        string? targetLanguage,
        CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<AiExecutionLog> Items, int TotalCount)> QueryExecutionLogsAsync(
        DateTimeOffset? fromUtc,
        string? agentKey,
        string? targetLanguage,
        AiExecutionStatus? status,
        string? traceId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<AiSafetyReport> Items, int TotalCount)> QuerySafetyReportsAsync(
        AiSafetyReportStatus? status,
        string? agentKey,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<AiSafetyReport?> FindSafetyReportByIdAsync(Guid reportId, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
