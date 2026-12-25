namespace LangLab.Content.Contracts;

public sealed record LanguageProfileDto(
    string Code,
    string DefaultVariant,
    string NativeName,
    IReadOnlyDictionary<string, string> DisplayNames,
    bool IsEnabled,
    string LevelScale,
    string WritingDirection,
    string AccentColor,
    IReadOnlyList<string> SpecialChars,
    string TtsVoice,
    string SttLocale,
    string NormalizationProfile);

public interface ILanguageRegistryReader
{
    Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken cancellationToken = default);
    Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken cancellationToken = default);
}

public interface IPublishedProgramReader
{
    Task<string[]> GetPublishedProgramsAsync(CancellationToken cancellationToken, string? locale = null);
}
