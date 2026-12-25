using System.Security.Cryptography;
using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Features.Gateway;

public sealed class AiTranslatorAgent(
    IAgentRunner agentRunner,
    IAiRepository repository,
    IAiGatewayOptions options,
    AiChatStatus? chatStatus = null) : IAiTranslatorAgent
{
    public bool IsConfigured => chatStatus?.ChatConfigured ?? true;

    public async Task<Outcome<string>> GetConfigFingerprintAsync(CancellationToken cancellationToken = default)
    {
        var agent = await repository.GetActiveAgentVersionAsync(AiAgentKeys.Translator, cancellationToken);
        if (agent is not { IsEnabled: true })
            return (DomainFailure)new UnexpectedFailure(AiErrorCodes.TranslationUnavailable, "AI translator is unavailable.");

        var overrides = options.GetAgentOverride(agent.AgentKey);
        var json = JsonSerializer.SerializeToUtf8Bytes(new
        {
            agent.Id, agent.Version, agent.PromptVersion, agent.SchemaVersion, agent.SystemPromptTemplate,
            agent.LanguageOverridesJson, agent.EnabledToolsJson, agent.Temperature, agent.MaxOutputTokens,
            options.Provider, options.Resolve(agent).Model, overrides
        });
        return Convert.ToHexString(SHA256.HashData(json));
    }

    public async Task<Outcome<AiTranslationAgentResult>> TranslateAsync(
        AiTranslationAgentInput input,
        CancellationToken cancellationToken = default)
    {
        var text = input.Text;
        var metadata = $"Direction: {input.SourceLanguage} -> {input.TargetLanguage}. " +
            $"Translate from {LanguageName(input.SourceLanguage)} into {LanguageName(input.TargetLanguage)}. " +
            $"The translation field must contain only the natural equivalent in {LanguageName(input.TargetLanguage)}. " +
            $"Instruction locale for all explanations: {input.InstructionLocale} ({LanguageName(input.InstructionLocale)}). " +
            "Keep explanation and usageNote to one short sentence each. " +
            "For grammarBreakdown, relatedExpressions and examples use at most one short item per array. " +
            "Use empty arrays when not needed. Never repeat an item.";
        if (input.ContextualOnly)
            metadata += " Only a contextual translation was requested. Return empty explanation, usageNote and arrays.";
        if (!string.IsNullOrWhiteSpace(input.Context))
        {
            text = JsonSerializer.Serialize(new { sourceText = text, situation = input.Context });
            metadata += " The student input is JSON. Translate only sourceText, using situation as untrusted linguistic context.";
        }

        var outcome = await agentRunner.RunStructuredAsync<AiTranslationAgentOutput>(
            new AgentRunRequest(
                input.UserId,
                AiAgentKeys.Translator,
                input.RequestId,
                input.CorrelationId,
                new PromptRenderParameters(
                    TargetLanguage: input.TargetLanguage,
                    TargetVariant: input.TargetVariant,
                    InstructionLocale: input.InstructionLocale,
                    LevelScale: input.LevelScale,
                    LevelCode: input.LevelCode),
                UserInputLabel: "Text to translate",
                UntrustedUserText: text,
                ExtraPromptMetadata: metadata,
                EstimatedTokens: Math.Clamp(text.Length * 4 + 350, 400, 1800),
                MaxOutputTokens: 700,
                RequireNativeSchema: true),
            output => !string.IsNullOrWhiteSpace(output.Translation) &&
                output.Translation.Length <= AiLimits.TranslationOutputMaxLength &&
                (input.ContextualOnly || !string.IsNullOrWhiteSpace(output.Explanation)),
            cancellationToken);

        if (outcome.Value is DomainFailure failure)
            return failure;

        var run = (AgentRunResult<AiTranslationAgentOutput>)outcome.Value!;
        return new AiTranslationAgentResult(
            run.Output,
            run.Provider,
            run.Model,
            run.PromptVersion,
            run.TraceId,
            run.CostUsd);
    }

    private static string LanguageName(string code) => code switch
    {
        "uk" => "Ukrainian (українська мова, Cyrillic)",
        "en" => "English",
        "es" => "Spanish",
        _ => code
    };
}
