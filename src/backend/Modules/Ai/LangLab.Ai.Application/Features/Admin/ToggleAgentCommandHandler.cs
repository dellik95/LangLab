using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class ToggleAgentCommandHandler(IAdminAiRepository repository)
{
    public async Task<Outcome<AdminAiAgentSummaryDto>> HandleAsync(
        string agentKey,
        bool isEnabled,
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

        foreach (var v in versions)
        {
            v.ToggleEnabled(isEnabled);
        }

        await repository.SaveChangesAsync(cancellationToken);

        var active = versions.FirstOrDefault(v => v.IsActive) ?? versions[0];
        var latestDraft = versions.FirstOrDefault(v => v.Status == AgentVersionStatus.Draft);
        var hasRollbackTarget = versions.Any(v => !v.IsActive && v.Status != AgentVersionStatus.Draft);

        return new AdminAiAgentSummaryDto(
            AgentKey: normalizedKey,
            IsEnabled: active.IsEnabled,
            ActiveVersionId: active.Id,
            ActiveVersion: active.Version,
            Provider: active.Provider,
            Model: active.Model,
            PromptVersion: active.PromptVersion,
            SchemaVersion: active.SchemaVersion,
            Temperature: active.Temperature,
            MaxOutputTokens: active.MaxOutputTokens,
            TimeoutSeconds: active.TimeoutSeconds,
            Status: active.Status.ToString(),
            EvalStatus: active.EvalStatus.ToString(),
            EvalPassRate: active.EvalPassRate,
            PublishedAtUtc: active.PublishedAtUtc,
            TotalVersions: versions.Count,
            HasRollbackTarget: hasRollbackTarget,
            LatestDraftVersionId: latestDraft?.Id);
    }
}
