using System.Text.Json;
using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Features.Profile;

internal static class ProfileMapping
{
    internal static UserLanguageProfile[] MatchingProfiles(User user, string language) =>
        user.LanguageProfiles.Where(lp => string.Equals(lp.TargetLanguage.Value.Trim(), language.Trim(),
            StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();

    internal static UserProfileDto MapDto(User user, UserProfile profile, UserLanguageProfile langProfile)
    {
        var goals = JsonSerializer.Deserialize<List<string>>(langProfile.GoalsJson) ?? [];
        var interests = JsonSerializer.Deserialize<List<string>>(langProfile.InterestsJson) ?? [];

        return new UserProfileDto(
            user.Id,
            user.Email,
            profile.DisplayName,
            profile.UiLocale,
            profile.NativeLanguage,
            profile.Timezone,
            profile.Theme,
            profile.ActiveTargetLanguage,
            profile.Version,
            new UserLanguageProfileDto(
                langProfile.TargetLanguage.Value,
                langProfile.LevelScale,
                langProfile.LevelCode,
                langProfile.DailyGoalPoints,
                langProfile.OnboardingStep,
                langProfile.CompletedAtUtc,
                goals,
                interests,
                langProfile.Version));
    }
}
