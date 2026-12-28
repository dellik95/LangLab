using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Contracts;
using LangLab.Translation.Contracts;
using LangLab.Translation.Domain.Constants;

namespace LangLab.Translation.Application.Features.Translation;

internal sealed record TranslationWork(
    PreparedTranslation Prepared,
    string Key,
    string? StandardKey,
    string PlainKey,
    string PlainStandardKey,
    bool HasExplicitRequestId)
{
    public TranslateTextRequest Input => Prepared.Request;
}

public sealed class TranslationPolicy(
    ILanguageRegistryReader registry,
    IEntitlementChecker entitlements,
    IAiTranslatorAgent translatorAgent,
    IUserSessionAccessor session,
    IFeatureAccessPipeline? featureAccess = null)
{
    private const string TranslatorQuotaScope = "translator";
    private readonly IFeatureAccessPipeline _featureAccess = featureAccess ?? FeatureAccessPipeline.FromEntitlementChecker(entitlements);
    internal async Task<Outcome<TranslationWork>[]> PrepareAsync(Guid userId, IReadOnlyList<TranslateTextRequest> inputs,
        LessonTranslationScope? lesson, CancellationToken ct)
    {
        var languages = await registry.GetActiveLanguagesAsync(ct);
        var results = new Outcome<TranslationWork>[inputs.Count];
        Task<Outcome<string>>? ai = null;
        for (var index = 0; index < inputs.Count; index++)
        {
            var normalized = Normalize(inputs[index], languages, session.Current.UiLocale);
            if (normalized.Value is DomainFailure error)
            {
                results[index] = error;
                continue;
            }

            var prepared = (PreparedTranslation)normalized.Value!;
            var request = prepared.Request;
            var plain = request.Operation == TranslationOperations.Plain;
            string? fingerprint = null;
            if (!plain)
            {
                // Check access even for a hit. A downgrade must take effect before reading prior AI output.
                ai ??= AiFingerprintAsync(userId, ct);
                var outcome = await ai;
                if (outcome.Value is DomainFailure denied)
                {
                    results[index] = denied;
                    continue;
                }
                fingerprint = TranslationIdentity.Create((string)outcome.Value!, prepared.TargetVariant, prepared.LevelScale);
            }

            var standard = TranslationIdentity.Standard(request.Text, request.SourceLanguage, request.TargetLanguage,
                request.InstructionLocale!);
            var lessonIdText = lesson?.LessonId.ToString("N") ?? "";
            var lessonVersionText = lesson?.Version.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
            var lessonRevText = lesson?.RevisionId?.ToString("N") ?? "";
            var plainKey = TranslationIdentity.Create("translation-v2", TranslationOperations.Plain, standard, "", "",
                lessonIdText, lessonVersionText, lessonRevText, "");
            var key = plain
                ? plainKey
                : TranslationIdentity.Create("translation-v2", request.Operation, standard, request.Context!, request.LevelCode!,
                    lessonIdText, lessonVersionText, lessonRevText, fingerprint ?? "");
            var hasExplicitRequestId = !string.IsNullOrWhiteSpace(inputs[index].RequestId);
            results[index] = new TranslationWork(prepared, key, plain ? standard : null, plainKey, standard, hasExplicitRequestId);
        }
        return results;
    }

    private async Task<Outcome<string>> AiFingerprintAsync(Guid userId, CancellationToken ct)
    {
        var decision = await _featureAccess.EvaluateAsync(
            new FeatureAccessContext(
                userId,
                RequiredFeature: EntitlementKeys.AiTranslator,
                QuotaResource: QuotaResourceKeys.AiTokens,
                QuotaScope: TranslatorQuotaScope),
            ct);
        if (!decision.IsAllowed && decision.Denial is not null)
            return decision.Denial.ToDomainFailure();
        return await translatorAgent.GetConfigFingerprintAsync(ct);
    }

    private static Outcome<PreparedTranslation> Normalize(TranslateTextRequest input, IReadOnlyList<LanguageProfileDto> languages, string sessionLocale)
    {
        var source = input.SourceLanguage?.Trim().ToLowerInvariant() ?? "";
        var locale = string.IsNullOrWhiteSpace(input.InstructionLocale)
            ? sessionLocale : input.InstructionLocale.Trim().ToLowerInvariant();
        var target = string.IsNullOrWhiteSpace(input.TargetLanguage)
            ? locale : input.TargetLanguage.Trim().ToLowerInvariant();
        var profile = languages.FirstOrDefault(l => l.IsEnabled &&
            ((l.Code == source && DefaultLocales.InstructionLocales.Contains(target)) ||
             (l.Code == target && DefaultLocales.InstructionLocales.Contains(source))));
        if (source == target || profile is null || !DefaultLocales.InstructionLocales.Contains(locale))
            return (DomainFailure)ValidationFailure.ForField("languagePair", "Unsupported translation direction or locale.", TranslationErrorCodes.InvalidLanguagePair);

        var level = input.LevelCode?.Trim().ToUpperInvariant() ?? ProficiencyLevels.Cefr[0];
        if (profile.LevelScale != DefaultLocales.CefrScale || !ProficiencyLevels.IsCefr(level))
            return (DomainFailure)ValidationFailure.ForField("levelCode", "Unsupported level for the selected language.");

        var text = input.Text?.Trim().Normalize() ?? "";
        if (text.Length == 0)
            return (DomainFailure)ValidationFailure.ForField("text", "Text to translate cannot be empty.", TranslationErrorCodes.TextRequired);
        if (text.Length > TranslationLimits.TextMaxLength)
            return (DomainFailure)ValidationFailure.ForField("text", "Text exceeds the translation limit.", TranslationErrorCodes.TextTooLong);

        var context = input.Context?.Trim().Normalize() ?? "";
        var requestId = string.IsNullOrWhiteSpace(input.RequestId) ? Guid.NewGuid().ToString("N") : input.RequestId.Trim();
        if (context.Length > TranslationLimits.ContextMaxLength || requestId.Length > TranslationLimits.RequestIdMaxLength)
            return (DomainFailure)ValidationFailure.ForField("request", "Context or request ID exceeds the supported length.");
        if (input.Operation switch
            {
                TranslationOperations.Plain => context.Length != 0,
                TranslationOperations.Contextual => context.Length == 0,
                TranslationOperations.Explain => false,
                _ => true
            })
            return (DomainFailure)ValidationFailure.ForField("operation", "Choose a compatible translation operation and context.");

        var request = new TranslateTextRequest(source, target, text, level, context, locale, requestId, input.Operation);
        var variant = profile.Code == target ? profile.DefaultVariant : target;
        return new PreparedTranslation(request, variant, profile.LevelScale);
    }
}
