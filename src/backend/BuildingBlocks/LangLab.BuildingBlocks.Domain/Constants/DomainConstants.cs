namespace LangLab.BuildingBlocks.Domain.Constants;

public static class ValidationLimits
{
    public const int EmailMaxLength = 256;
    public const int SlugMaxLength = 120;
    public const int LanguageCodeMaxLength = 16;
    public const int TwoLetterRegionLength = 2;
    public const int LevelScaleMaxLength = 32;
    public const int LevelCodeMaxLength = 32;
    public const int DisplayNameMaxLength = 120;
    public const int PasswordMinLength = 10;
    public const int PasswordMaxLength = 128;
    public const int TitleMaxLength = 200;
    public const int SummaryMaxLength = 1000;
}

public static class FieldNames
{
    public const string Email = "email";
    public const string Password = "password";
    public const string DisplayName = "displayName";
    public const string TargetLanguage = "targetLanguage";
    public const string InstructionLocale = "instructionLocale";
    public const string UiLocale = "uiLocale";
    public const string LevelScale = "levelScale";
    public const string LevelCode = "levelCode";
    public const string Slug = "slug";
    public const string Title = "title";
    public const string Token = "token";
    public const string Consent = "consent";
    public const string TargetStatus = "targetStatus";
    public const string Position = "position";
}

public static class ErrorCodes
{
    public const string ValidationFailed = "validation.failed";
    public const string InvalidEmail = "validation.email.invalid";
    public const string EmailRequired = "validation.email.required";
    public const string LanguageCodeRequired = "validation.language_code.required";
    public const string LanguageCodeInvalid = "validation.language_code.invalid";
    public const string LevelScaleRequired = "validation.level_scale.required";
    public const string LevelCodeRequired = "validation.level_code.required";
    public const string SlugRequired = "validation.slug.required";
    public const string SlugInvalid = "validation.slug.invalid";
    public const string NotFound = "resource.not_found";
    public const string Conflict = "resource.conflict";
    public const string Unauthorized = "auth.unauthorized";
    public const string Forbidden = "auth.forbidden";
    public const string RateLimited = "rate_limit.exceeded";
    public const string UnexpectedFailure = "system.unexpected_failure";
}

public static class DefaultLocales
{
    public const string Ukrainian = "uk";
    public const string English = "en";
    public static IReadOnlyList<string> InstructionLocales { get; } = Array.AsReadOnly<string>([Ukrainian, English]);
    public const string Spanish = "es";
    public const string SpanishSpain = "es-ES";
    public const string CefrScale = "CEFR";
    public const string DefaultTimezone = "UTC";
}

public static class ProficiencyLevels
{
    public static IReadOnlyList<string> Cefr { get; } = Array.AsReadOnly<string>(["A1", "A2", "B1", "B2", "C1", "C2"]);

    public static bool IsCefr(string? value) => Cefr.Contains(value, StringComparer.OrdinalIgnoreCase);
}
