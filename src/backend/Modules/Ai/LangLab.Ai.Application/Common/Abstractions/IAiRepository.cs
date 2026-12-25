using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Common.Abstractions;

public interface IAiRepository : IAiBudget, IExecutionJournal
{
    Task<AgentVersion?> GetActiveAgentVersionAsync(string agentKey, CancellationToken cancellationToken = default);
    Task AddSafetyReportAsync(AiSafetyReport report, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AiSafetyReport>> GetRecentSafetyReportsAsync(int limit, CancellationToken cancellationToken = default);
}
