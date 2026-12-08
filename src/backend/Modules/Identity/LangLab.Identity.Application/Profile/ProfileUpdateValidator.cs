using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Identity.Domain.Constants;

namespace LangLab.Identity.Application.Profile;

internal static class ProfileUpdateValidator
{
    internal static ValidationFailure? Validate(PatchUserProfileRequest request, string effectiveTargetLanguage, bool languageEnabled)
    {
        var fieldErrors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (request.DisplayName is not null &&
            (string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Trim().Length > ValidationLimits.DisplayNameMaxLength))
        {
            fieldErrors[FieldNames.DisplayName] = [$"Display name must be between 1 and {ValidationLimits.DisplayNameMaxLength} characters."];
        }

        if (request.UiLocale is not null &&
            !string.Equals(request.UiLocale, DefaultLocales.Ukrainian, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(request.UiLocale, DefaultLocales.English, StringComparison.OrdinalIgnoreCase))
        {
            fieldErrors[FieldNames.UiLocale] = ["UI locale must be 'uk' or 'en'."];
        }

        if (request.DailyMinutes.HasValue && !OnboardingConstants.AllowedDailyMinutes.Contains(request.DailyMinutes.Value))
        {
            fieldErrors["dailyMinutes"] = [$"Daily minutes must be one of: {string.Join(", ", OnboardingConstants.AllowedDailyMinutes)}."];
        }

        if (request.LevelCode is not null &&
            !OnboardingConstants.AllowedCefrLevels.Contains(request.LevelCode.Trim().ToUpperInvariant()))
        {
            fieldErrors[FieldNames.LevelCode] = [$"Level code must be one of: {string.Join(", ", OnboardingConstants.AllowedCefrLevels)}."];
        }

        if (!languageEnabled)
        {
            fieldErrors[FieldNames.TargetLanguage] = [$"Target language '{effectiveTargetLanguage}' is not available."];
        }

        return fieldErrors.Count > 0 ? ValidationFailure.FromFields(fieldErrors) : null;
    }
}
