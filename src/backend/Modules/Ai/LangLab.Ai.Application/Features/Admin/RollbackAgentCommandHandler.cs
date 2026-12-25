using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.Admin.AgentVersionMapping;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class RollbackAgentCommandHandler(
    IAdminAiRepository repository,
    IClock clock)
{
    public async Task<Outcome<AdminAgentVersionDto>> HandleAsync(
        string agentKey,
        Guid? targetVersionId,
        Guid adminUserId,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = agentKey.Trim().ToLowerInvariant();
        var versions = await repository.GetAgentVersionsByKeyAsync(normalizedKey, track: true, cancellationToken);
        if (versions.Count == 0)
        {
            return new DomainFailure(new NotFoundFailure(
                AiErrorCodes.AgentNotConfigured,
                $"AI agent '{normalizedKey}' was not found."));
        }

        AgentVersion? target;
        if (targetVersionId.HasValue)
        {
            target = versions.FirstOrDefault(v => v.Id == targetVersionId.Value && !v.IsActive && v.Status != AgentVersionStatus.Draft);
        }
        else
        {
            target = versions
                .Where(v => !v.IsActive && v.Status != AgentVersionStatus.Draft)
                .OrderByDescending(v => v.PublishedAtUtc ?? v.CreatedAtUtc)
                .ThenByDescending(v => v.Version)
                .FirstOrDefault();
        }

        if (target is null)
        {
            return new DomainFailure(new ConflictFailure(
                AiErrorCodes.RollbackUnavailable,
                $"No previously published version is available to roll back agent '{normalizedKey}'."));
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
