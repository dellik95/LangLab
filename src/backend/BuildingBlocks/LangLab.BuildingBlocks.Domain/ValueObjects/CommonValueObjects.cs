using System.Text.RegularExpressions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.BuildingBlocks.Domain.ValueObjects;

public readonly partial record struct LanguageCode
{
    private const char SubtagSeparator = '-';

    [GeneratedRegex("^[a-z]{2,3}(-[A-Za-z0-9]{2,8})*$", RegexOptions.CultureInvariant)]
    private static partial Regex Bcp47Regex();

    public string Value { get; }

    private LanguageCode(string value) => Value = value;

    public static Outcome<LanguageCode> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.TargetLanguage,
                "Language code is required.",
                ErrorCodes.LanguageCodeRequired);
        }

        var parts = value.Trim().Split(SubtagSeparator);
        parts[0] = parts[0].ToLowerInvariant();
        if (parts.Length > 1 && parts[1].Length == ValidationLimits.TwoLetterRegionLength)
        {
            parts[1] = parts[1].ToUpperInvariant();
        }

        var canonical = string.Join(SubtagSeparator, parts);
        if (canonical.Length > ValidationLimits.LanguageCodeMaxLength || !Bcp47Regex().IsMatch(canonical))
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.TargetLanguage,
                $"Invalid BCP-47 language code '{value}'.",
                ErrorCodes.LanguageCodeInvalid);
        }

        return new LanguageCode(canonical);
    }

    public static LanguageCode FromTrusted(string value) => new(value);

    public override string ToString() => Value;
}

public readonly record struct Level
{
    public string Scale { get; }
    public string Code { get; }

    private Level(string scale, string code)
    {
        Scale = scale;
        Code = code;
    }

    public static Outcome<Level> Create(string? scale, string? code)
    {
        if (string.IsNullOrWhiteSpace(scale))
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.LevelScale,
                "Level scale is required.",
                ErrorCodes.LevelScaleRequired);
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.LevelCode,
                "Level code is required.",
                ErrorCodes.LevelCodeRequired);
        }

        var normalizedScale = scale.Trim().ToUpperInvariant();
        var normalizedCode = code.Trim().ToUpperInvariant();

        if (normalizedScale.Length > ValidationLimits.LevelScaleMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.LevelScale,
                $"Level scale cannot exceed {ValidationLimits.LevelScaleMaxLength} characters.",
                ErrorCodes.ValidationFailed);
        }

        if (normalizedCode.Length > ValidationLimits.LevelCodeMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.LevelCode,
                $"Level code cannot exceed {ValidationLimits.LevelCodeMaxLength} characters.",
                ErrorCodes.ValidationFailed);
        }

        return new Level(normalizedScale, normalizedCode);
    }

    public static Level FromTrusted(string scale, string code) => new(scale, code);

    public override string ToString() => $"{Scale}:{Code}";
}

public readonly partial record struct Email
{
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();

    public string Value { get; }
    public string Normalized => Value.ToUpperInvariant();

    private Email(string value) => Value = value;

    public static Outcome<Email> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Email,
                "Email is required.",
                ErrorCodes.EmailRequired);
        }

        var trimmed = value.Trim().ToLowerInvariant();
        if (trimmed.Length > ValidationLimits.EmailMaxLength || !EmailRegex().IsMatch(trimmed))
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Email,
                "Email address format is invalid.",
                ErrorCodes.InvalidEmail);
        }

        return new Email(trimmed);
    }

    public static Email FromTrusted(string value) => new(value);

    public override string ToString() => Value;
}

public readonly partial record struct Slug
{
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugRegex();

    public string Value { get; }

    private Slug(string value) => Value = value;

    public static Outcome<Slug> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Slug,
                "Slug is required.",
                ErrorCodes.SlugRequired);
        }

        var normalized = value.Trim().ToLowerInvariant();
        if (normalized.Length > ValidationLimits.SlugMaxLength || !SlugRegex().IsMatch(normalized))
        {
            return (DomainFailure)ValidationFailure.ForField(
                FieldNames.Slug,
                "Slug must contain lowercase letters, digits, and single hyphens.",
                ErrorCodes.SlugInvalid);
        }

        return new Slug(normalized);
    }

    public static Slug FromTrusted(string value) => new(value);

    public override string ToString() => Value;
}
