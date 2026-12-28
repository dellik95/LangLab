using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Domain.Entities;

namespace LangLab.Translation.Application.Features.Translation;

public sealed class AiTranslationProvider(
    IAiTranslatorAgent translatorAgent,
    IEntitlementChecker entitlements,
    IClock? clock = null,
    IFeatureAccessPipeline? featureAccess = null) : ITranslationProvider
{
    private const string TranslatorQuotaScope = "translator";
    private readonly IFeatureAccessPipeline _featureAccess = featureAccess ?? FeatureAccessPipeline.FromEntitlementChecker(entitlements);
    public string Name => TranslationProviderNames.Ai;
    public TranslationProviderLimits Limits { get; } = new(1, TranslationLimits.TextMaxLength, TranslationUnitTypes.Utf16Chars);

    public bool IsReady(TranslationProviderSettings settings) =>
        string.IsNullOrEmpty(settings.Endpoint) && string.IsNullOrEmpty(settings.Region);

    public bool Supports(TranslateTextRequest input) =>
        input.Operation is TranslationOperations.Contextual or TranslationOperations.Explain;

    public async Task<IReadOnlyList<Outcome<TranslationProviderResult>>> GenerateBatchAsync(
        Guid userId, IReadOnlyList<PreparedTranslation> inputs, string traceId, TranslationProviderSettings settings,
        CancellationToken ct, TranslationExecutionContext? context = null)
    {
        var results = new List<Outcome<TranslationProviderResult>>();
        foreach (var input in inputs)
        {
            ct.ThrowIfCancellationRequested();
            if (context is not null && clock is not null && clock.UtcNow >= context.DeadlineUtc)
            {
                results.Add((DomainFailure)new UnexpectedFailure(TranslationErrorCodes.ProviderTimeout, "AI translation deadline exceeded."));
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

    private async Task<Outcome<TranslationProviderResult>> GenerateAsync(
        Guid userId, PreparedTranslation input, string correlationId, bool isAdminProbe, CancellationToken cancellationToken)
    {
        var decision = await _featureAccess.EvaluateAsync(
            new FeatureAccessContext(
                userId,
                RequiredFeature: EntitlementKeys.AiTranslator,
                QuotaResource: isAdminProbe ? null : QuotaResourceKeys.AiTokens,
                QuotaScope: TranslatorQuotaScope),
            cancellationToken);
        if (!decision.IsAllowed && decision.Denial is not null)
            return decision.Denial.ToDomainFailure();

        var request = input.Request;
        var sourceLang = request.SourceLanguage;
        var targetLang = request.TargetLanguage;
        var instructionLocale = request.InstructionLocale!;
        var levelCode = request.LevelCode!;
        var text = request.Text;

        var requestId = isAdminProbe
            ? Guid.NewGuid().ToString("N")
            : (!string.IsNullOrWhiteSpace(request.RequestId)
                ? $"tr:{request.RequestId}"
                : TranslationIdentity.Create("ai-run", userId.ToString("N"), request.Operation, sourceLang, targetLang,
                    instructionLocale, levelCode, text, request.Context ?? ""));
        if (requestId.Length > TranslationLimits.RequestIdMaxLength)
            requestId = TranslationIdentity.Create(requestId);

        var outcome = await translatorAgent.TranslateAsync(
            new AiTranslationAgentInput(
                userId,
                requestId,
                correlationId,
                sourceLang,
                targetLang,
                input.TargetVariant,
                instructionLocale,
                input.LevelScale,
                levelCode,
                text,
                request.Context,
                request.Operation == TranslationOperations.Contextual),
            cancellationToken);

        if (outcome.Value is DomainFailure failure)
            return failure;

        var run = (AiTranslationAgentResult)outcome.Value!;
        var output = new TranslationOutput(
            run.Output.Translation,
            run.Output.Explanation,
            run.Output.GrammarBreakdown?.Select(b => new TranslationBreakdownItemDto(b.Term, b.Meaning, b.GrammarNote)).ToArray(),
            run.Output.RelatedExpressions?.Select(r => new RelatedExpressionDto(r.Expression, r.Translation, r.UsageHint)).ToArray(),
            run.Output.UsageNote,
            run.Output.Examples);

        return new TranslationProviderResult(output, run.Provider, run.Model, run.PromptVersion, run.TraceId, run.CostUsd);
    }
}
