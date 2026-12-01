using System.Text.Json;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Gateway;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Ai.Application.Translation;

public sealed record TranslationAgentOutput(
    string Translation,
    string Explanation,
    IReadOnlyList<TranslationBreakdownItemDto>? GrammarBreakdown,
    IReadOnlyList<RelatedExpressionDto>? RelatedExpressions,
    string? UsageNote,
    IReadOnlyList<string>? Examples);

public sealed class ContextualTranslatorHandler(
    IAgentRunner agentRunner,
    IAiRepository repository,
    IAiGatewayOptions options,
    IClock clock)
{
    private static readonly HashSet<(string Source, string Target)> AllowedPairs =
    [
        ("uk", "es"),
        ("es", "uk"),
        ("en", "es"),
        ("es", "en")
    ];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<Outcome<TranslationResultDto>> TranslateAsync(
        Guid userId,
        TranslateTextRequest request,
        string correlationId,
        CancellationToken cancellationToken = default)
    {
        var sourceLang = (request.SourceLanguage ?? string.Empty).Trim().ToLowerInvariant();
        var targetLang = (request.TargetLanguage ?? string.Empty).Trim().ToLowerInvariant();
        var text = (request.Text ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(text))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "text",
                "Text to translate cannot be empty.",
                AiErrorCodes.TextRequired));
        }

        if (text.Length > AiLimits.TranslationTextMaxLength)
        {
            return new DomainFailure(ValidationFailure.ForField(
                "text",
                $"Text exceeds maximum length of {AiLimits.TranslationTextMaxLength} characters.",
                AiErrorCodes.TextTooLong));
        }

        if (!AllowedPairs.Contains((sourceLang, targetLang)))
        {
            return new DomainFailure(ValidationFailure.ForField(
                "languagePair",
                $"Unsupported translation pair '{sourceLang}->{targetLang}'. Supported pairs: uk↔es, en↔es.",
                AiErrorCodes.InvalidLanguagePair));
        }

        var instructionLocale = ResolveInstructionLocale(sourceLang, targetLang, request.InstructionLocale);
        var learningTargetLanguage = sourceLang == "es" || targetLang == "es" ? "es" : targetLang;
        var levelCode = NormalizeLevelCode(request.LevelCode);
        var requestId = string.IsNullOrWhiteSpace(request.RequestId)
            ? Guid.NewGuid().ToString("N")
            : request.RequestId.Trim();

        var instructionLangDisplay = instructionLocale == "uk"
            ? "Ukrainian (українська мова, uk)"
            : "English (en)";
        var metadata = $"Direction: {sourceLang} -> {targetLang}. Instruction locale for all explanations: {instructionLocale} ({instructionLangDisplay}). MANDATORY: Write explanation, grammarBreakdown.meaning, grammarBreakdown.grammarNote, relatedExpressions.translation, relatedExpressions.usageHint, usageNote, and example glosses strictly in {instructionLangDisplay}. Learner level: CEFR {levelCode}.";
        if (!string.IsNullOrWhiteSpace(request.Context))
        {
            var safeContext = request.Context.Trim();
            if (safeContext.Length > AiLimits.TranslationContextMaxLength)
            {
                safeContext = safeContext[..AiLimits.TranslationContextMaxLength];
            }
            metadata += $" Situation context: {safeContext}";
        }

        var runOutcome = await agentRunner.RunStructuredAsync<TranslationAgentOutput>(
            new AgentRunRequest(
                userId,
                AiAgentKeys.Translator,
                requestId,
                correlationId,
                new PromptRenderParameters(
                    TargetLanguage: learningTargetLanguage,
                    TargetVariant: learningTargetLanguage == "es" ? "es-ES" : learningTargetLanguage,
                    InstructionLocale: instructionLocale,
                    LevelScale: "CEFR",
                    LevelCode: levelCode),
                UserInputLabel: "Text to translate",
                UntrustedUserText: text,
                ExtraPromptMetadata: metadata,
                EstimatedTokens: Math.Clamp(text.Length * 4 + 350, 400, 1800),
                MaxOutputTokens: 700),
            IsValidOutput,
            cancellationToken);

        if (runOutcome.Value is DomainFailure failure)
        {
            return failure;
        }

        var result = (AgentRunResult<TranslationAgentOutput>)runOutcome.Value;
        var output = result.Output;
        var breakdown = (output.GrammarBreakdown ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item.Term))
            .ToArray();
        var related = (output.RelatedExpressions ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item.Expression))
            .ToArray();
        var examples = (output.Examples ?? [])
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .ToArray();
        var usageNote = (output.UsageNote ?? string.Empty).Trim();

        // Persist TranslationEntry only once per idempotent requestId (after schema validation!)
        var existingEntry = await repository.GetTranslationByRequestIdAsync(userId, requestId, cancellationToken);
        if (existingEntry is null)
        {
            var explanationPayload = JsonSerializer.Serialize(
                new StoredExplanationPayload(output.Explanation.Trim(), breakdown, related, usageNote, examples),
                JsonOptions);

            existingEntry = TranslationEntry.Create(
                userId,
                requestId,
                sourceLang,
                targetLang,
                instructionLocale,
                levelCode,
                text,
                output.Translation.Trim(),
                explanationPayload,
                result.TraceId,
                clock.UtcNow);

            await repository.AddTranslationEntryAsync(existingEntry, cancellationToken);
        }

        return new TranslationResultDto(
            existingEntry.Id,
            requestId,
            sourceLang,
            targetLang,
            instructionLocale,
            levelCode,
            text,
            output.Translation.Trim(),
            output.Explanation.Trim(),
            breakdown,
            related,
            usageNote,
            examples,
            result.PromptVersion,
            result.Model,
            result.TraceId,
            result.FromIdempotentCache,
            existingEntry.CreatedAtUtc);
    }

    public async Task<IReadOnlyList<TranslationHistoryItemDto>> GetHistoryAsync(
        Guid userId,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        var entries = await repository.GetUserTranslationsAsync(userId, Math.Clamp(limit, 1, 50), cancellationToken);
        return entries.Select(MapHistoryItem).ToArray();
    }

    public async Task<CommandOutcome> DeleteHistoryItemAsync(
        Guid userId,
        Guid entryId,
        CancellationToken cancellationToken = default)
    {
        var deleted = await repository.DeleteUserTranslationAsync(userId, entryId, cancellationToken);
        return deleted
            ? Success.Value
            : new DomainFailure(new NotFoundFailure(AiErrorCodes.TranslationNotFound, "Translation history entry not found."));
    }

    public async Task<AiQuotaSummaryDto> GetQuotaSummaryAsync(
        Guid userId,
        string agentKey = AiAgentKeys.Translator,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = clock.UtcNow;
        var periodKey = nowUtc.ToString("yyyy-MM");
        var quota = await repository.GetOrCreateQuotaAsync(
            userId,
            agentKey,
            periodKey,
            options.DefaultMonthlyTokenLimit,
            options.DefaultMonthlySpendCapUsd,
            nowUtc,
            cancellationToken);

        return new AiQuotaSummaryDto(
            quota.AgentKey,
            quota.PeriodKey,
            quota.MonthlyTokenLimit,
            quota.UsedTokens,
            quota.ReservedTokens,
            quota.RemainingTokens,
            quota.MonthlySpendCapUsd,
            quota.SpentUsd,
            options.Provider,
            options.Region,
            options.EnforceEuResidency);
    }

    private static bool IsValidOutput(TranslationAgentOutput output) =>
        !string.IsNullOrWhiteSpace(output.Translation)
        && !string.IsNullOrWhiteSpace(output.Explanation);

    private static string ResolveInstructionLocale(string sourceLang, string targetLang, string? explicitLocale)
    {
        var candidate = (explicitLocale ?? string.Empty).Trim().ToLowerInvariant();
        if (candidate is "uk" or "en")
        {
            return candidate;
        }

        if (sourceLang is "uk" or "en") return sourceLang;
        if (targetLang is "uk" or "en") return targetLang;
        return "uk";
    }

    private static string NormalizeLevelCode(string? levelCode)
    {
        var normalized = (levelCode ?? "A1").Trim().ToUpperInvariant();
        return normalized is "A1" or "A2" or "B1" or "B2" or "C1" or "C2" ? normalized : "A1";
    }

    private static TranslationHistoryItemDto MapHistoryItem(TranslationEntry entry)
    {
        StoredExplanationPayload? payload = null;
        try
        {
            payload = JsonSerializer.Deserialize<StoredExplanationPayload>(entry.ExplanationJson, JsonOptions);
        }
        catch (JsonException)
        {
            // Keep graceful empty fallback for malformed legacy rows
        }

        return new TranslationHistoryItemDto(
            entry.Id,
            entry.SourceLanguage,
            entry.TargetLanguage,
            entry.InstructionLocale,
            entry.LevelCode,
            entry.SourceText,
            entry.TranslatedText,
            payload?.Explanation ?? string.Empty,
            payload?.GrammarBreakdown ?? [],
            payload?.RelatedExpressions ?? [],
            payload?.UsageNote ?? string.Empty,
            payload?.Examples ?? [],
            entry.TraceId,
            entry.CreatedAtUtc);
    }

    private sealed record StoredExplanationPayload(
        string Explanation,
        IReadOnlyList<TranslationBreakdownItemDto> GrammarBreakdown,
        IReadOnlyList<RelatedExpressionDto> RelatedExpressions,
        string UsageNote,
        IReadOnlyList<string> Examples);
}
