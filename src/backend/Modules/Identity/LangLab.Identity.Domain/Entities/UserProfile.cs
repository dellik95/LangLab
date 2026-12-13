using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Identity.Domain.Entities;

public sealed class UserProfile
{
    private UserProfile() { }

    public Guid UserId { get; private set; }
    public string DisplayName { get; private set; } = string.Empty;
    public string UiLocale { get; private set; } = DefaultLocales.Ukrainian;
    public string NativeLanguage { get; private set; } = DefaultLocales.Ukrainian;
    public string Timezone { get; private set; } = OnboardingConstants.DefaultTimezone;
    public UiTheme Theme { get; private set; } = UiTheme.System;
    public string ActiveTargetLanguage { get; private set; } = DefaultLocales.Spanish;
    public int Version { get; private set; } = 1;
    public byte[] RowVersion { get; private set; } = [];

    public static UserProfile CreateDefault(
        Guid userId,
        string displayName,
        string uiLocale,
        string activeTargetLanguage) => new()
    {
        UserId = userId,
        DisplayName = displayName,
        UiLocale = uiLocale,
        NativeLanguage = uiLocale,
        Timezone = OnboardingConstants.DefaultTimezone,
        Theme = UiTheme.System,
        ActiveTargetLanguage = activeTargetLanguage,
        Version = 1
    };

    public void Update(
        string? displayName,
        string? uiLocale,
        string? nativeLanguage,
        string? timezone,
        UiTheme? theme,
        string? activeTargetLanguage)
    {
        if (displayName is not null)
        {
            DisplayName = displayName.Trim();
        }

        if (uiLocale is not null)
        {
            UiLocale = uiLocale;
        }

        if (nativeLanguage is not null)
        {
            NativeLanguage = nativeLanguage;
        }

        if (timezone is not null)
        {
            Timezone = timezone.Trim();
        }

        if (theme.HasValue)
        {
            Theme = theme.Value;
        }

        if (activeTargetLanguage is not null)
        {
            ActiveTargetLanguage = activeTargetLanguage;
        }

        Version++;
    }

    public void AnonymizeForDeletion()
    {
        DisplayName = "Deleted User";
        Timezone = OnboardingConstants.DefaultTimezone;
        Version++;
    }
}
