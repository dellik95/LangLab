using System.Text.RegularExpressions;
using LangLab.Translation.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Translation.Application.Features.Translation;

public sealed record TranslationChange(Guid Revision, string? Text, string? Provider);
public sealed record StandardTranslation(string SourceLanguage, string TargetLanguage, string Text, string Translation,
    string InstructionLocale, string LevelCode);

public sealed record TranslationNumberRange(decimal Min, decimal? Max, bool Integer = true, int? DecimalPlaces = null)
{
    internal bool Accepts(decimal value) => value >= Min && (Max is null || value <= Max)
        && (!Integer || decimal.Truncate(value) == value)
        && (DecimalPlaces is null || decimal.Round(value, DecimalPlaces.Value) == value);
}

public sealed record TranslationAdminOptions
{
    public TranslationNumberRange Priority { get; } = new(1, 100);
    public TranslationNumberRange TimeoutSeconds { get; } = new(1, 120);
    public TranslationNumberRange RetryCount { get; } = new(0, 3);
    public TranslationNumberRange RequestsPerMinute { get; } = new(0, int.MaxValue);
    public TranslationNumberRange MonthlyCharacterLimit { get; } = new(0, null);
    public TranslationNumberRange CircuitFailures { get; } = new(0, 100);
    public TranslationNumberRange CircuitSeconds { get; } = new(1, 3600);
    public TranslationNumberRange PricePerMillion { get; } = new(0, 100000, false, TranslationLimits.PriceScale);
    public string ManagedProvider => TranslationProviderNames.Ai;
    public string RegionPattern => "^[a-z0-9-]{0,40}$";
    public string LanguagePattern => TranslationGeneration.LanguagePattern;
    public int LanguageCodeMaxLength => TranslationLimits.LanguageCodeMaxLength;
    public int LanguagesMaxLength => 500;
    public int TextMaxLength => TranslationLimits.TextMaxLength;
    public int TranslationMaxLength => TranslationLimits.OutputMaxLength;
    public int PageSize => 25;
    public const string Standard = "standard";
    public const string Private = "private";
    public const string Oldest = "oldest";
    public const string ByText = "text";
    public IReadOnlyList<string> ContentTypes => TranslationContentTypes.All;
    public IReadOnlyList<string> AccessTypes { get; } = [Private, Standard];
    public IReadOnlyList<string> SortOptions { get; } = [Oldest, ByText];
}

public static class TranslationAdminValidator
{
    public static TranslationAdminOptions Options { get; } = new();

    public static bool InvalidProvider(string name, TranslationProviderConfiguration input) =>
        input.Name != name || !Options.Priority.Accepts(input.Priority) || !Options.TimeoutSeconds.Accepts(input.TimeoutSeconds) ||
        !Options.RetryCount.Accepts(input.RetryCount) || !Options.MonthlyCharacterLimit.Accepts(input.MonthlyCharacterLimit) ||
        !Options.PricePerMillion.Accepts(input.PricePerMillion) || !Options.RequestsPerMinute.Accepts(input.RequestsPerMinute) ||
        !Options.CircuitFailures.Accepts(input.CircuitFailures) || !Options.CircuitSeconds.Accepts(input.CircuitSeconds) ||
        input.Region is null || !Regex.IsMatch(input.Region, Options.RegionPattern) ||
        string.IsNullOrEmpty(input.Languages) || input.Languages.Length > Options.LanguagesMaxLength ||
        !input.Languages.Split(',').All(TranslationGeneration.IsLanguageCode);

    public static bool InvalidStandard(StandardTranslation input) =>
        string.IsNullOrWhiteSpace(input.Text) || input.Text.Length > TranslationLimits.TextMaxLength || string.IsNullOrWhiteSpace(input.Translation) ||
                input.Translation.Length > TranslationLimits.OutputMaxLength || !TranslationGeneration.IsLanguageCode(input.SourceLanguage) ||
                !TranslationGeneration.IsLanguageCode(input.TargetLanguage) || input.TargetLanguage == input.SourceLanguage || !DefaultLocales.InstructionLocales.Contains(input.InstructionLocale) ||
                !ProficiencyLevels.Cefr.Contains(input.LevelCode);

    public static bool ValidEdit(string? text) => !string.IsNullOrWhiteSpace(text) && text.Length <= TranslationLimits.OutputMaxLength;
}
