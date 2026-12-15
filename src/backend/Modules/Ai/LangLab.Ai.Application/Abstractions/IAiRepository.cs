using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Abstractions;

public interface IAiRepository : IAiBudget, IExecutionJournal
{
    Task<AgentVersion?> GetActiveAgentVersionAsync(string agentKey, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TranslationEntry>> GetUserTranslationsAsync(Guid userId, int limit, CancellationToken cancellationToken = default);
    Task<bool> DeleteUserTranslationAsync(Guid userId, Guid entryId, CancellationToken cancellationToken = default);
    Task AddSafetyReportAsync(AiSafetyReport report, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AiSafetyReport>> GetRecentSafetyReportsAsync(int limit, CancellationToken cancellationToken = default);
}
