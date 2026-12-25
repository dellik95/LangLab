using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Application.Features.Profile;

public sealed record UserLanguageProfileDto(
    string TargetLanguage,
    string LevelScale,
    string? LevelCode,
    int DailyGoalPoints,
    OnboardingStep OnboardingStep,
    DateTimeOffset? CompletedAtUtc,
    IReadOnlyList<string> Goals,
    IReadOnlyList<string> Interests,
    int Version);

public sealed record UserProfileDto(
    Guid UserId,
    string Email,
    string DisplayName,
    string UiLocale,
    string NativeLanguage,
    string Timezone,
    UiTheme Theme,
    string ActiveTargetLanguage,
    int Version,
    UserLanguageProfileDto ActiveLanguageProfile);

public sealed record PatchUserProfileRequest(
    int ExpectedVersion,
    string? DisplayName = null,
    string? UiLocale = null,
    string? NativeLanguage = null,
    string? Timezone = null,
    UiTheme? Theme = null,
    string? ActiveTargetLanguage = null,
    string? LevelCode = null,
    int? DailyGoalPoints = null,
    OnboardingStep? OnboardingStep = null,
    IReadOnlyList<string>? Goals = null,
    IReadOnlyList<string>? Interests = null,
    bool CompleteOnboarding = false);

public sealed record UpdateUiLocaleRequest(string UiLocale);

public sealed record UpdateUiLocaleResponse(string UiLocale, int ProfileVersion);
