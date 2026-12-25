using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Constants;

namespace LangLab.Identity.Application.Features.Profile;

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

        if (request.NativeLanguage is not null && LanguageCode.Create(request.NativeLanguage).Value is DomainFailure)
            fieldErrors["nativeLanguage"] = ["Choose a valid native language code."];

        if (request.Timezone is not null && (string.IsNullOrWhiteSpace(request.Timezone) ||
            request.Timezone.Trim().Length > IdentityLimits.TimezoneMaxLength ||
            !TimeZoneInfo.TryFindSystemTimeZoneById(request.Timezone.Trim(), out _)))
            fieldErrors["timezone"] = ["Choose a valid time zone."];

        if (request.DailyGoalPoints.HasValue && !OnboardingConstants.AllowedDailyGoalPoints.Contains(request.DailyGoalPoints.Value))
        {
            fieldErrors["dailyGoalPoints"] = [$"Daily goal points must be one of: {string.Join(", ", OnboardingConstants.AllowedDailyGoalPoints)}."];
        }

        if (request.LevelCode is not null &&
            !ProficiencyLevels.Cefr.Contains(request.LevelCode.Trim().ToUpperInvariant()))
        {
            fieldErrors[FieldNames.LevelCode] = [$"Level code must be one of: {string.Join(", ", ProficiencyLevels.Cefr)}."];
        }

        if (!languageEnabled)
        {
            fieldErrors[FieldNames.TargetLanguage] = [$"Target language '{effectiveTargetLanguage}' is not available."];
        }

        return fieldErrors.Count > 0 ? ValidationFailure.FromFields(fieldErrors) : null;
    }
}
