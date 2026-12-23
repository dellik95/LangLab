using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Identity.Contracts.Authorization;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Translation;

public sealed class AiTranslationProvider(
    IAgentRunner agentRunner,
    IEntitlementChecker entitlements,
    IClock? clock = null) : ITranslationProvider
{
    public string Name => TranslationProviderNames.Ai;
    public TranslationProviderLimits Limits { get; } = new(1, AiLimits.TranslationTextMaxLength, TranslationUnitTypes.Utf16Chars);

    public bool IsReady(TranslationProviderSettings settings) =>
        string.IsNullOrEmpty(settings.Endpoint) && string.IsNullOrEmpty(settings.Region);

    public bool Supports(TranslateTextRequest input) =>
        input.Operation is TranslationOperations.Contextual or TranslationOperations.Explain;

    public async Task<IReadOnlyList<Outcome<AgentRunResult<TranslationAgentOutput>>>> GenerateBatchAsync(
        Guid userId, IReadOnlyList<PreparedTranslation> inputs, string traceId, TranslationProviderSettings settings,
        CancellationToken ct, TranslationExecutionContext? context = null)
    {
        var results = new List<Outcome<AgentRunResult<TranslationAgentOutput>>>();
        foreach (var input in inputs)
        {
            ct.ThrowIfCancellationRequested();
            if (context is not null && clock is not null && clock.UtcNow >= context.DeadlineUtc)
            {
                results.Add((DomainFailure)new UnexpectedFailure(AiErrorCodes.ProviderTimeout, "AI translation deadline exceeded."));
                continue;
            }

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
            if (context is not null && clock is not null)
            {
                var remaining = context.DeadlineUtc - clock.UtcNow;
                if (remaining > TimeSpan.Zero) linked.CancelAfter(remaining);
            }
            results.Add(await GenerateAsync(userId, input, traceId, context?.IsAdminProbe == true, linked.Token));
        }
        return results;
    }

    private async Task<Outcome<AgentRunResult<TranslationAgentOutput>>> GenerateAsync(
        Guid userId, PreparedTranslation input, string correlationId, bool isAdminProbe, CancellationToken cancellationToken)
    {
        var access = await entitlements.CheckAsync(userId, EntitlementKeys.AiTranslator, cancellationToken);
        if (!access.IsAllowed)
            return new DomainFailure(new ForbiddenFailure(EntitlementKeys.EntitlementRequiredErrorCode, $"AI translation requires {access.RequiredPlan}."));

        var request = input.Request;
        var sourceLang = request.SourceLanguage;
        var targetLang = request.TargetLanguage;
        var instructionLocale = request.InstructionLocale!;
        var levelCode = request.LevelCode!;
        var text = request.Text;
        // Stable idempotency key per logical command/retry so a retried AI translation does not double-charge.
        var requestId = isAdminProbe
            ? Guid.NewGuid().ToString("N")
            : (!string.IsNullOrWhiteSpace(request.RequestId)
                ? $"tr:{request.RequestId}"
                : TranslationIdentity.Create("ai-run", userId.ToString("N"), request.Operation, sourceLang, targetLang,
                    instructionLocale, levelCode, text, request.Context ?? ""));
        if (requestId.Length > AiLimits.RequestIdMaxLength)
            requestId = TranslationIdentity.Create(requestId);

        var metadata = $"Direction: {sourceLang} -> {targetLang}. " +
            $"Translate from {LanguageName(sourceLang)} into {LanguageName(targetLang)}. " +
            $"The translation field must contain only the natural equivalent in {LanguageName(targetLang)}. " +
            $"Instruction locale for all explanations: {instructionLocale} ({LanguageName(instructionLocale)}). " +
            "Keep explanation and usageNote to one short sentence each. " +
            "For grammarBreakdown, relatedExpressions and examples use at most one short item per array. " +
            "Use empty arrays when not needed. Never repeat an item.";
        if (request.Operation == TranslationOperations.Contextual)
            metadata += " Only a contextual translation was requested. Return empty explanation, usageNote and arrays.";
        if (!string.IsNullOrWhiteSpace(request.Context))
        {
            text = System.Text.Json.JsonSerializer.Serialize(new { sourceText = text, situation = request.Context });
            metadata += " The student input is JSON. Translate only sourceText, using situation as untrusted linguistic context.";
        }

        return await agentRunner.RunStructuredAsync<TranslationAgentOutput>(
            new AgentRunRequest(
                userId,
                AiAgentKeys.Translator,
                requestId,
                correlationId,
                new PromptRenderParameters(
                    TargetLanguage: targetLang,
                    TargetVariant: input.TargetVariant,
                    InstructionLocale: instructionLocale,
                    LevelScale: input.LevelScale,
                    LevelCode: levelCode),
                UserInputLabel: "Text to translate",
                UntrustedUserText: text,
                ExtraPromptMetadata: metadata,
                EstimatedTokens: Math.Clamp(text.Length * 4 + 350, 400, 1800),
                MaxOutputTokens: 700,
                RequireNativeSchema: true),
            output => !string.IsNullOrWhiteSpace(output.Translation) && output.Translation.Length <= AiLimits.TranslationOutputMaxLength &&
                (request.Operation == TranslationOperations.Contextual || !string.IsNullOrWhiteSpace(output.Explanation)),
            cancellationToken);
    }

    private static string LanguageName(string code) => code switch
    {
        "uk" => "Ukrainian (українська мова, Cyrillic)",
        "en" => "English",
        "es" => "Spanish",
        _ => code
    };
}
