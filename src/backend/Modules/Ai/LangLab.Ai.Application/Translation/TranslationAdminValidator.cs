using System.Text.RegularExpressions;
using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;

namespace LangLab.Ai.Application.Translation;

public sealed record TranslationChange(Guid Revision, string? Text, string? Provider);
public sealed record StandardTranslation(string SourceLanguage, string TargetLanguage, string Text, string Translation,
    string InstructionLocale, string LevelCode);

public static class TranslationAdminValidator
{
    public static bool InvalidProvider(string name, TranslationProviderConfiguration input) =>
        input.Name != name || !TranslationEndpoints.IsAllowed(name, input.Endpoint) || input.Priority is < 1 or > 100 || input.TimeoutSeconds is < 1 or > 120 ||
                input.RetryCount is < 0 or > 3 || input.MonthlyCharacterLimit < 0 || input.PricePerMillion is < 0 or > 100000 ||
                input.RequestsPerMinute < 0 || input.CircuitFailures is < 0 or > 100 || input.CircuitSeconds is < 1 or > 3600 ||
                input.Region is null || !Regex.IsMatch(input.Region, "^[a-z0-9-]{0,40}$") ||
                string.IsNullOrEmpty(input.Languages) || input.Languages.Length > 500 ||
                !input.Languages.Split(',').All(ContextualTranslatorHandler.IsLanguageCode);

    public static bool InvalidStandard(StandardTranslation input) =>
        string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > AiLimits.TranslationTextMaxLength || string.IsNullOrWhiteSpace(input.Translation) ||
                input.Translation.Length > AiLimits.TranslationOutputMaxLength || !ContextualTranslatorHandler.IsLanguageCode(input.SourceLanguage) ||
                !ContextualTranslatorHandler.IsLanguageCode(input.TargetLanguage) || input.TargetLanguage == input.SourceLanguage || input.InstructionLocale is not ("uk" or "en") ||
                input.LevelCode is not ("A1" or "A2" or "B1" or "B2" or "C1" or "C2");

    public static bool ValidEdit(string? text) => !string.IsNullOrWhiteSpace(text) && text.Length <= AiLimits.TranslationOutputMaxLength;
}
