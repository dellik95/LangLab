using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.Admin.AgentVersionMapping;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class CreateVersionCommandHandler(
    IAdminAiRepository repository,
    PromptTemplateRenderer promptRenderer,
    IClock clock)
{
    public async Task<Outcome<AdminAgentVersionDto>> HandleAsync(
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
}
