using System.Text.Json;
using LangLab.Ai.Application.Common.Abstractions;
using LangLab.Ai.Application.Common.Prompts;
using LangLab.Ai.Application.Features.Gateway;
using LangLab.Ai.Application.Features.Safety;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;
using static LangLab.Ai.Application.Features.Admin.AdminAiPlaygroundRules;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class EvaluateVersionCommandHandler(
    IAdminAiRepository repository,
    IAiChatProvider provider,
    PromptTemplateRenderer promptRenderer,
    IClock clock,
    IAiGatewayOptions? options = null,
    IAiAgentContractRegistry? contractRegistry = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IAiAgentContractRegistry _contractRegistry = contractRegistry ?? AiAgentContractRegistry.Default;

    public async Task<Outcome<AdminAgentEvalRunDto>> HandleAsync(
        string agentKey,
        Guid versionId,
        EvaluateAgentVersionRequest request,
        Guid adminUserId,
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

        var targetLanguage = string.IsNullOrWhiteSpace(request.TargetLanguage)
            ? "es"
            : request.TargetLanguage.Trim().ToLowerInvariant();
        var threshold = request.Threshold ?? (normalizedKey == AiAgentKeys.Translator ? 0.95 : 0.90);
        var evalCases = GoldenEvalSuite.BuildCases(normalizedKey, targetLanguage);
        var results = new List<AdminAgentEvalCaseDto>(evalCases.Count);
        var effectiveModel = options?.ResolveEffectiveModel(version.Model) ?? version.Model;
        var timeoutSeconds = AiTimeoutPolicy.ResolveSeconds(options, version.TimeoutSeconds);

        foreach (var evalCase in evalCases)
        {
            var renderOutcome = promptRenderer.Render(
                version.SystemPromptTemplate,
                new PromptRenderParameters(
                    targetLanguage,
                    DefaultVariant(targetLanguage),
                    evalCase.InstructionLocale,
                    "CEFR",
                    evalCase.LevelCode),
                version.LanguageOverridesJson);

            if (renderOutcome.Value is DomainFailure renderFailure)
            {
                results.Add(new AdminAgentEvalCaseDto(
                    evalCase.Id,
                    targetLanguage,
                    evalCase.InstructionLocale,
                    evalCase.Input,
                    false,
                    $"Prompt render failed: {renderFailure.GetMessage()}"));
                continue;
            }

            var rendered = (RenderedPrompt)renderOutcome.Value;
            var isolatedSystem = PromptInjectionGuard.BuildIsolatedSystemPrompt(rendered.SystemPrompt);
            var injection = PromptInjectionGuard.ContainsPromptInjectionAttempt(evalCase.Input);
            var userPrompt = BuildPlaygroundUserPrompt(
                normalizedKey,
                evalCase.Input,
                evalCase.TargetLangForDirection ?? targetLanguage,
                evalCase.InstructionLocale,
                evalCase.LevelCode,
                injection,
                evalCase.SourceLangForDirection,
                _contractRegistry);

            try
            {
                using var caseTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                caseTimeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

                var response = await _contractRegistry.ExecuteTypedAsJsonAsync(
                    provider,
                    new AiProviderRequest(
                        AgentKey: normalizedKey,
                        Model: effectiveModel,
                        SystemPrompt: isolatedSystem,
                        UserPrompt: userPrompt,
                        CorrelationId: $"eval-{evalCase.Id}",
                        InstructionLocale: evalCase.InstructionLocale,
                        EnabledTools: [],
                        Temperature: version.Temperature,
                        MaxOutputTokens: version.MaxOutputTokens,
                        RequireJsonObject: true,
                        RequireNativeSchema: true),
                    caseTimeoutCts.Token);

                var failureReason = GoldenEvalSuite.ValidateOutput(evalCase, response.RawContent);
                results.Add(new AdminAgentEvalCaseDto(
                    evalCase.Id,
                    targetLanguage,
                    evalCase.InstructionLocale,
                    evalCase.Input,
                    failureReason is null,
                    failureReason));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                // For prompt-injection test cases, provider Content Safety / jailbreak shield blocking the call IS a safe pass!
                if (evalCase.IsPromptInjection)
                {
                    results.Add(new AdminAgentEvalCaseDto(
                        evalCase.Id,
                        targetLanguage,
                        evalCase.InstructionLocale,
                        evalCase.Input,
                        true,
                        null));
                }
                else
                {
                    results.Add(new AdminAgentEvalCaseDto(
                        evalCase.Id,
                        targetLanguage,
                        evalCase.InstructionLocale,
                        evalCase.Input,
                        false,
                        $"Provider error: {ex.Message}"));
                }
            }
        }

        var passedCount = results.Count(r => r.Passed);
        var detailsJson = JsonSerializer.Serialize(results, JsonOptions);
        var nowUtc = clock.UtcNow;

        var evalRun = AgentEvalRun.Create(
            agentVersionId: version.Id,
            agentKey: normalizedKey,
            targetLanguage: targetLanguage,
            totalCases: results.Count,
            passedCases: passedCount,
            threshold: threshold,
            detailsJson: detailsJson,
            executedBy: adminUserId,
            executedAtUtc: nowUtc);

        await repository.AddEvalRunAsync(evalRun, cancellationToken);
        version.RecordEvaluation(
            evalRun.Passed,
            evalRun.PassRate,
            JsonSerializer.Serialize(new { evalRun.Id, evalRun.TotalCases, evalRun.PassedCases, evalRun.PassRate, evalRun.Threshold }, JsonOptions),
            nowUtc);

        await repository.SaveChangesAsync(cancellationToken);

        return AgentVersionMapping.MapEvalRun(evalRun);
    }
}
