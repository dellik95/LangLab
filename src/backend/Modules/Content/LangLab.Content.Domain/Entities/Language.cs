using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.Primitives;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Domain.Entities;

public sealed class Language
{
    private Language() { }

    public LanguageCode Code { get; private set; }
    public string DefaultVariant { get; private set; } = string.Empty;
    public string NativeName { get; private set; } = string.Empty;
    public string DisplayNamesJson { get; private set; } = "{}";
    public bool IsEnabled { get; private set; }
    public string LevelScale { get; private set; } = DefaultLocales.CefrScale;
    public WritingDirection WritingDirection { get; private set; } = WritingDirection.Ltr;
    public string AccentColor { get; private set; } = SpanishLanguageSeed.AccentColor;
    public string SpecialCharsJson { get; private set; } = "[]";
    public string TtsVoice { get; private set; } = string.Empty;
    public string SttLocale { get; private set; } = string.Empty;
    public string NormalizationProfile { get; private set; } = string.Empty;

    public static Language Create(
        LanguageCode code,
        string defaultVariant,
        string nativeName,
        string displayNamesJson,
        bool isEnabled,
        string levelScale,
        WritingDirection writingDirection,
        string accentColor,
        string specialCharsJson,
        string ttsVoice,
        string sttLocale,
        string normalizationProfile) => new()
    {
        Code = code,
        DefaultVariant = defaultVariant,
        NativeName = nativeName,
        DisplayNamesJson = displayNamesJson,
        IsEnabled = isEnabled,
        LevelScale = levelScale,
        WritingDirection = writingDirection,
        AccentColor = accentColor,
        SpecialCharsJson = specialCharsJson,
        TtsVoice = ttsVoice,
        SttLocale = sttLocale,
        NormalizationProfile = normalizationProfile
    };
}
