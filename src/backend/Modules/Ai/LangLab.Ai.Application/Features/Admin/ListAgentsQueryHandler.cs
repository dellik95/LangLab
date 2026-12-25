using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Domain.Enums;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class ListAgentsQueryHandler(IAdminAiRepository repository, IAiGatewayOptions options)
{
    public async Task<IReadOnlyList<AdminAiAgentSummaryDto>> HandleAsync(CancellationToken cancellationToken = default)
    {
        var allVersions = await repository.GetAllAgentVersionsAsync(cancellationToken);
        var grouped = allVersions
            .GroupBy(v => v.AgentKey, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase);

        var summaries = new List<AdminAiAgentSummaryDto>();
        foreach (var group in grouped)
        {
            var versions = group.OrderByDescending(v => v.Version).ToList();
            var active = options.Resolve(versions.FirstOrDefault(v => v.IsActive) ?? versions.First());
            var latestDraft = versions.FirstOrDefault(v => v.Status == AgentVersionStatus.Draft);
            var hasRollbackTarget = versions.Any(v => !v.IsActive && v.Status != AgentVersionStatus.Draft);

            summaries.Add(new AdminAiAgentSummaryDto(
                AgentKey: group.Key,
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
                LatestDraftVersionId: latestDraft?.Id));
        }

        return summaries;
    }
}
