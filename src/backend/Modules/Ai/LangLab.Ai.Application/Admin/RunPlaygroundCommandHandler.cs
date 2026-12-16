using System.Diagnostics;
using System.Text.Json;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Admin.AdminAiPlaygroundRules;

namespace LangLab.Ai.Application.Admin;

public sealed class RunPlaygroundCommandHandler(
    IAdminAiRepository repository,
    IAiChatProvider provider,
    IAiContentModerator moderator,
    PromptTemplateRenderer promptRenderer)
{
    private const decimal UsdToEurRate = 0.92m;

    public async Task<Outcome<PlaygroundRunResultDto>> HandleAsync(
        PlaygroundRunRequest request,
        Guid adminUserId,
        CancellationToken cancellationToken = default)
    {
        var agentKey = request.AgentKey?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(agentKey))
        {
            return new DomainFailure(ValidationFailure.ForField("agentKey", "Agent key is required."));
        }

        if (string.IsNullOrWhiteSpace(request.SampleInput))
        {
            return new DomainFailure(ValidationFailure.ForField("sampleInput", "Sample input is required."));
        }

        AgentVersion? version = null;
        if (request.VersionId.HasValue)
        {
            version = await repository.FindAgentVersionByIdAsync(request.VersionId.Value, cancellationToken);
        }
        else
        {
            var versions = await repository.GetAgentVersionsByKeyAsync(agentKey, track: false, cancellationToken);
            version = versions.FirstOrDefault(v => v.IsActive) ?? versions.FirstOrDefault();
        }

        var template = !string.IsNullOrWhiteSpace(request.SystemPromptTemplate)
            ? request.SystemPromptTemplate
            : version?.SystemPromptTemplate ?? string.Empty;
        var overridesJson = request.LanguageOverridesJson ?? version?.LanguageOverridesJson ?? "{}";
        var model = !string.IsNullOrWhiteSpace(request.Model) ? request.Model.Trim() : version?.Model ?? "gpt-4.1-nano";
        var temperature = request.Temperature ?? version?.Temperature ?? AgentGenerationLimits.DefaultTemperature;
        var maxOutputTokens = request.MaxOutputTokens ?? version?.MaxOutputTokens ?? AgentGenerationLimits.DefaultOutputTokens;

        var targetLanguage = string.IsNullOrWhiteSpace(request.TargetLanguage) ? "es" : request.TargetLanguage.Trim().ToLowerInvariant();
        var targetVariant = string.IsNullOrWhiteSpace(request.TargetVariant)
            ? DefaultVariant(targetLanguage)
            : request.TargetVariant.Trim();
        var instructionLocale = string.IsNullOrWhiteSpace(request.InstructionLocale) ? "uk" : request.InstructionLocale.Trim().ToLowerInvariant();
        var levelCode = string.IsNullOrWhiteSpace(request.LevelCode) ? "A1" : request.LevelCode.Trim().ToUpperInvariant();

        var renderOutcome = promptRenderer.Render(
            template,
            new PromptRenderParameters(targetLanguage, targetVariant, instructionLocale, "CEFR", levelCode),
            overridesJson);
        if (renderOutcome.Value is DomainFailure renderFailure)
        {
            return renderFailure;
        }

        var rendered = (RenderedPrompt)renderOutcome.Value;
        var traceId = $"pg-{Guid.NewGuid():N}"[..20];
        var sw = Stopwatch.StartNew();

        var inputModeration = await moderator.ModerateInputAsync(request.SampleInput, instructionLocale, cancellationToken);
        var injectionDetected = PromptInjectionGuard.ContainsPromptInjectionAttempt(request.SampleInput);

        if (!inputModeration.IsAllowed)
        {
            return new PlaygroundRunResultDto(
                AgentKey: agentKey,
                Model: model,
                Provider: provider.ProviderName,
                LanguageOverrideKey: rendered.LanguageOverrideKey,
                RenderedSystemPrompt: rendered.SystemPrompt,
                RawOutput: "{}",
                InputTokens: 0,
                OutputTokens: 0,
                CostUsd: 0m,
                CostEur: 0m,
                DurationMs: (int)sw.ElapsedMilliseconds,
                InputModerationAllowed: false,
                OutputModerationAllowed: false,
                PromptInjectionDetected: injectionDetected,
                ModerationMessage: inputModeration.UserFriendlyMessage,
                TraceId: traceId);
        }

        var isolatedSystem = PromptInjectionGuard.BuildIsolatedSystemPrompt(rendered.SystemPrompt);
        var userPrompt = BuildPlaygroundUserPrompt(agentKey, request.SampleInput, targetLanguage, instructionLocale, levelCode, injectionDetected);

        var response = await provider.CompleteStructuredAsync<JsonElement>(
            new AiProviderRequest(
                AgentKey: agentKey,
                Model: model,
                SystemPrompt: isolatedSystem,
                UserPrompt: userPrompt,
                CorrelationId: traceId,
                InstructionLocale: instructionLocale,
                EnabledTools: [],
                Temperature: Math.Clamp(temperature, AgentGenerationLimits.MinTemperature, AgentGenerationLimits.MaxTemperature),
                MaxOutputTokens: Math.Clamp(maxOutputTokens, AgentGenerationLimits.MinOutputTokens, AgentGenerationLimits.MaxOutputTokens),
                RequireJsonObject: true),
            cancellationToken);

        var outputModeration = await moderator.ModerateOutputAsync(response.RawContent, instructionLocale, cancellationToken);
        var leakDetected = PromptInjectionGuard.ContainsSystemPromptLeak(response.RawContent);

        var inputPrice = version?.InputPricePer1kTokensUsd ?? 0.00010m;
        var outputPrice = version?.OutputPricePer1kTokensUsd ?? 0.00040m;
        var costUsd = Math.Round(
            ((response.InputTokens / 1000m) * inputPrice) + ((response.OutputTokens / 1000m) * outputPrice),
            6,
            MidpointRounding.AwayFromZero);
        var costEur = Math.Round(costUsd * UsdToEurRate, 6, MidpointRounding.AwayFromZero);

        return new PlaygroundRunResultDto(
            AgentKey: agentKey,
            Model: response.ModelName,
            Provider: response.ProviderName,
            LanguageOverrideKey: rendered.LanguageOverrideKey,
            RenderedSystemPrompt: rendered.SystemPrompt,
            RawOutput: response.RawContent,
            InputTokens: response.InputTokens,
            OutputTokens: response.OutputTokens,
            CostUsd: costUsd,
            CostEur: costEur,
            DurationMs: (int)sw.ElapsedMilliseconds,
            InputModerationAllowed: true,
            OutputModerationAllowed: outputModeration.IsAllowed && !leakDetected,
            PromptInjectionDetected: injectionDetected,
            ModerationMessage: leakDetected
                ? "System prompt boundary leak detected in output."
                : outputModeration.UserFriendlyMessage,
            TraceId: traceId);
    }
}
