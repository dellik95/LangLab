using System.Text.Json;
using LangLab.Identity.Domain.Entities;

namespace LangLab.Identity.Application.Profile;

internal static class ProfileMapping
{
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
                langProfile.DailyMinutes,
                langProfile.OnboardingStep,
                langProfile.CompletedAtUtc,
                goals,
                interests,
                langProfile.Version));
    }
}
