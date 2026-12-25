using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.Admin.AgentVersionMapping;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class PublishVersionCommandHandler(
    IAdminAiRepository repository,
    IClock clock)
{
    public async Task<Outcome<AdminAgentVersionDto>> HandleAsync(
        string agentKey,
        Guid versionId,
        Guid adminUserId,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = agentKey.Trim().ToLowerInvariant();
        var versions = await repository.GetAgentVersionsByKeyAsync(normalizedKey, track: true, cancellationToken);
        var target = versions.FirstOrDefault(v => v.Id == versionId);
        if (target is null)
        {
            return new DomainFailure(new NotFoundFailure(
                AiErrorCodes.AgentVersionNotFound,
                $"Agent version '{versionId}' was not found for agent '{normalizedKey}'."));
        }

        // Mandatory Golden Eval Gate (#98 [AG2])
        if (target.EvalStatus != AgentEvalStatus.Passed)
        {
            return new DomainFailure(new ConflictFailure(
                AiErrorCodes.EvalGateRequired,
                "Cannot publish an AI agent version until it passes the Golden Evaluation gate."));
        }

        var nowUtc = clock.UtcNow;
        foreach (var v in versions.Where(v => v.IsActive && v.Id != target.Id))
        {
            v.Archive();
        }

        target.Publish(adminUserId, nowUtc);
        await repository.SaveChangesAsync(cancellationToken);

        return MapVersion(target);
    }
}
