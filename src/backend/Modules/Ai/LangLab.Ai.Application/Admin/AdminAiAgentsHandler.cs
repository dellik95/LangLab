using System.Text.Json;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Admin;

public sealed class AdminAiAgentsHandler(
    IAdminAiRepository repository,
    PromptTemplateRenderer promptRenderer,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<AdminAiAgentSummaryDto>> ListAgentsAsync(CancellationToken cancellationToken = default)
    {
        var allVersions = await repository.GetAllAgentVersionsAsync(cancellationToken);
        var grouped = allVersions
            .GroupBy(v => v.AgentKey, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase);

        var summaries = new List<AdminAiAgentSummaryDto>();
        foreach (var group in grouped)
        {
            var versions = group.OrderByDescending(v => v.Version).ToList();
            var active = versions.FirstOrDefault(v => v.IsActive) ?? versions.First();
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

    public async Task<Outcome<AdminAgentDetailDto>> GetAgentDetailAsync(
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

    public async Task<Outcome<AdminAgentVersionDto>> CreateVersionAsync(
        string agentKey,
        CreateAgentVersionRequest request,
        Guid adminUserId,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = agentKey.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedKey))
        {
            return new DomainFailure(ValidationFailure.ForField("agentKey", "Agent key is required."));
        }

        if (string.IsNullOrWhiteSpace(request.Model) || string.IsNullOrWhiteSpace(request.Provider))
        {
            return new DomainFailure(ValidationFailure.ForField("model", "Provider and model are required."));
        }

        var overridesJson = string.IsNullOrWhiteSpace(request.LanguageOverridesJson) ? "{}" : request.LanguageOverridesJson.Trim();
        var renderValidation = promptRenderer.Render(
            request.SystemPromptTemplate,
            new PromptRenderParameters("es", "es-ES", "uk", "CEFR", "A1"),
            overridesJson);
        if (renderValidation.Value is DomainFailure failure)
        {
            return failure;
        }

        var existingVersions = await repository.GetAgentVersionsByKeyAsync(normalizedKey, track: false, cancellationToken);
        var nextVersion = existingVersions.Count == 0 ? 1 : existingVersions.Max(v => v.Version) + 1;
        var currentEnabled = existingVersions.FirstOrDefault(v => v.IsActive)?.IsEnabled ?? true;
        var promptVersion = string.IsNullOrWhiteSpace(request.PromptVersion)
            ? $"{normalizedKey}-v{nextVersion}"
            : request.PromptVersion.Trim();
        var schemaVersion = string.IsNullOrWhiteSpace(request.SchemaVersion) ? "1.0" : request.SchemaVersion.Trim();
        var enabledToolsJson = string.IsNullOrWhiteSpace(request.EnabledToolsJson) ? "[]" : request.EnabledToolsJson.Trim();

        var created = AgentVersion.Create(
            agentKey: normalizedKey,
            version: nextVersion,
            provider: request.Provider,
            model: request.Model,
            promptVersion: promptVersion,
            schemaVersion: schemaVersion,
            systemPromptTemplate: request.SystemPromptTemplate,
            timeoutSeconds: request.TimeoutSeconds > 0 ? request.TimeoutSeconds : AiLimits.DefaultTimeoutSeconds,
            inputPricePer1kTokensUsd: request.InputPricePer1kTokensUsd,
            outputPricePer1kTokensUsd: request.OutputPricePer1kTokensUsd,
            isActive: false,
            createdAtUtc: clock.UtcNow,
            enabledToolsJson: enabledToolsJson,
            temperature: request.Temperature,
            maxOutputTokens: request.MaxOutputTokens > 0 ? request.MaxOutputTokens : 700,
            languageOverridesJson: overridesJson,
            notes: request.Notes,
            isEnabled: currentEnabled,
            status: AgentVersionStatus.Draft);

        await repository.AddAgentVersionAsync(created, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapVersion(created);
    }

    public async Task<Outcome<AdminAgentVersionDto>> UpdateDraftVersionAsync(
        string agentKey,
        Guid versionId,
        CreateAgentVersionRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = agentKey.Trim().ToLowerInvariant();
        var version = await repository.FindAgentVersionByIdAsync(versionId, cancellationToken);
        if (version is null || !string.Equals(version.AgentKey, normalizedKey, StringComparison.OrdinalIgnoreCase))
        {
            return new DomainFailure(new NotFoundFailure(
                AiErrorCodes.AgentVersionNotFound,
                $"Agent version '{versionId}' was not found for agent '{normalizedKey}'."));
        }

        if (version.Status != AgentVersionStatus.Draft)
        {
            return new DomainFailure(new ConflictFailure(
                AiErrorCodes.AgentVersionNotDraft,
                "Only draft versions can be edited directly. Create a new draft version instead."));
        }

        var overridesJson = string.IsNullOrWhiteSpace(request.LanguageOverridesJson) ? "{}" : request.LanguageOverridesJson.Trim();
        var renderValidation = promptRenderer.Render(
            request.SystemPromptTemplate,
            new PromptRenderParameters("es", "es-ES", "uk", "CEFR", "A1"),
            overridesJson);
        if (renderValidation.Value is DomainFailure failure)
        {
            return failure;
        }

        version.UpdateDraft(
            provider: request.Provider,
            model: request.Model,
            promptVersion: string.IsNullOrWhiteSpace(request.PromptVersion) ? version.PromptVersion : request.PromptVersion,
            schemaVersion: string.IsNullOrWhiteSpace(request.SchemaVersion) ? version.SchemaVersion : request.SchemaVersion,
            systemPromptTemplate: request.SystemPromptTemplate,
            enabledToolsJson: string.IsNullOrWhiteSpace(request.EnabledToolsJson) ? "[]" : request.EnabledToolsJson,
            languageOverridesJson: overridesJson,
            temperature: request.Temperature,
            maxOutputTokens: request.MaxOutputTokens > 0 ? request.MaxOutputTokens : version.MaxOutputTokens,
            timeoutSeconds: request.TimeoutSeconds > 0 ? request.TimeoutSeconds : version.TimeoutSeconds,
            inputPricePer1kTokensUsd: request.InputPricePer1kTokensUsd,
            outputPricePer1kTokensUsd: request.OutputPricePer1kTokensUsd,
            notes: request.Notes);

        await repository.SaveChangesAsync(cancellationToken);
        return MapVersion(version);
    }

    public async Task<Outcome<AdminAiAgentSummaryDto>> ToggleAgentAsync(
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

    public async Task<Outcome<AdminAgentVersionDto>> PublishVersionAsync(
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

    public async Task<Outcome<AdminAgentVersionDto>> RollbackAgentAsync(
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

    internal static AdminAgentVersionDto MapVersion(AgentVersion v) => new(
        v.Id,
        v.AgentKey,
        v.Version,
        v.Provider,
        v.Model,
        v.PromptVersion,
        v.SchemaVersion,
        v.SystemPromptTemplate,
        v.EnabledToolsJson,
        v.LanguageOverridesJson,
        v.Temperature,
        v.MaxOutputTokens,
        v.TimeoutSeconds,
        v.InputPricePer1kTokensUsd,
        v.OutputPricePer1kTokensUsd,
        v.IsActive,
        v.IsEnabled,
        v.Status.ToString(),
        v.Notes,
        v.PublishedAtUtc,
        v.PublishedBy,
        v.EvalStatus.ToString(),
        v.EvalPassRate,
        v.EvalPassedAtUtc,
        v.EvalSummaryJson,
        v.CreatedAtUtc);

    internal static AdminAgentEvalRunDto MapEvalRun(AgentEvalRun r)
    {
        AdminAgentEvalCaseDto[] cases;
        try
        {
            cases = JsonSerializer.Deserialize<AdminAgentEvalCaseDto[]>(r.DetailsJson, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            cases = [];
        }

        return new AdminAgentEvalRunDto(
            r.Id,
            r.AgentVersionId,
            r.AgentKey,
            r.TargetLanguage,
            r.TotalCases,
            r.PassedCases,
            r.PassRate,
            r.Threshold,
            r.Passed,
            cases,
            r.ExecutedBy,
            r.ExecutedAtUtc);
    }
}
