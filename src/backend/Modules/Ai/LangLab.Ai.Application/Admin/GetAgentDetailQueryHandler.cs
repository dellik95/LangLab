using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Admin.AgentVersionMapping;

namespace LangLab.Ai.Application.Admin;

public sealed class GetAgentDetailQueryHandler(IAdminAiRepository repository)
{
    public async Task<Outcome<AdminAgentDetailDto>> HandleAsync(
        string agentKey,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = agentKey.Trim().ToLowerInvariant();
        var versions = await repository.GetAgentVersionsByKeyAsync(normalizedKey, track: false, cancellationToken);
        if (versions.Count == 0)
        {
            return new DomainFailure(new NotFoundFailure(
                AiErrorCodes.AgentNotConfigured,
                $"AI agent '{normalizedKey}' was not found."));
        }

        var evalRuns = await repository.GetEvalRunsByAgentKeyAsync(normalizedKey, 20, cancellationToken);
        var active = versions.FirstOrDefault(v => v.IsActive) ?? versions[0];

        return new AdminAgentDetailDto(
            AgentKey: normalizedKey,
            IsEnabled: active.IsEnabled,
            Versions: versions.Select(MapVersion).ToArray(),
            RecentEvalRuns: evalRuns.Select(MapEvalRun).ToArray());
    }
}
