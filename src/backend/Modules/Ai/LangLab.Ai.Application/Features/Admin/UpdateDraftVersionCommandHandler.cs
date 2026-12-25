using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.Admin.AgentVersionMapping;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class UpdateDraftVersionCommandHandler(
    IAdminAiRepository repository,
    PromptTemplateRenderer promptRenderer)
{
    public async Task<Outcome<AdminAgentVersionDto>> HandleAsync(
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
}
