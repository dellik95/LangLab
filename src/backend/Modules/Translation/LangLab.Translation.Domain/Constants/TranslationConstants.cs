namespace LangLab.Translation.Domain.Constants;

public static class TranslationSchema
{
    public const string Name = "translation";
    public const string MigrationsHistoryTable = "__EFMigrationsHistory";
}

public static class TranslationContentTypes
{
    public const string Word = "word";
    public const string Phrase = "phrase";
    public const string Sentence = "sentence";
    public const string Block = "block";
    public static IReadOnlyList<string> All { get; } = [Word, Phrase, Sentence, Block];
}

public static class TranslationErrorCodes
{
    public const string RequestConflict = "ai.request_conflict";
    public const string InvalidLanguagePair = "ai.invalid_language_pair";
    public const string TextRequired = "ai.text_required";
    public const string TextTooLong = "ai.text_too_long";
    public const string SchemaValidationFailed = "ai.schema_validation_failed";
    public const string ProviderTimeout = "ai.provider_timeout";
    public const string ProviderRateLimited = "ai.provider_rate_limited";
    public const string ProviderUnavailable = "ai.provider_unavailable";
    public const string TranslationQuotaExceeded = "translation_quota_exceeded";
    public const string TranslationUnavailable = "translation_unavailable";
    public const string TranslationProviderUnavailable = "translation_provider_unavailable";
    public const string TranslationNotFound = "ai.translation_not_found";
}

public static class TranslationLimits
{
    public const int PriceScale = 4;
    public const int CostDecimalPlaces = 6;
    public const int ProviderRetrySeconds = 30;
    public const int ProviderMaxLength = 64;
    public const int ModelMaxLength = 128;
    public const int VersionMaxLength = 32;
    public const int RequestIdMaxLength = 128;
    public const int TraceIdMaxLength = 128;
    public const int LanguageCodeMaxLength = 16;
    public const int LevelCodeMaxLength = 16;
    public const int TextMaxLength = 4000;
    public const int OutputMaxLength = 12000;
    public const int ContextMaxLength = 300;
}
