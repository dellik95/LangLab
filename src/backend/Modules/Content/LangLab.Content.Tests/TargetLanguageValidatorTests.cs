using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.Content.Application.Features.Curriculum.Languages;
using LangLab.Content.Contracts;
using LangLab.Content.Domain.Constants;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class TargetLanguageValidatorTests
{
    private static readonly LanguageProfileDto SpanishProfile = new(
        SpanishLanguageSeed.Code,
        SpanishLanguageSeed.DefaultVariant,
        SpanishLanguageSeed.NativeName,
        new Dictionary<string, string> { [DefaultLocales.Ukrainian] = "Іспанська", [DefaultLocales.English] = "Spanish" },
        true,
        SpanishLanguageSeed.LevelScale,
        "ltr",
        SpanishLanguageSeed.AccentColor,
        ["ñ", "á", "é", "í", "ó", "ú", "ü", "¿", "¡"],
        SpanishLanguageSeed.TtsVoice,
        SpanishLanguageSeed.SttLocale,
        SpanishLanguageSeed.NormalizationProfile);

    [Fact]
    public async Task ValidateActiveLanguageAsync_EnabledSpanish_ReturnsProfile()
    {
        var validator = new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile]));

        var outcome = await validator.ValidateActiveLanguageAsync(DefaultLocales.Spanish);

        var profile = outcome switch
        {
            LanguageProfileDto dto => dto,
            DomainFailure failure => throw new Xunit.Sdk.XunitException($"Unexpected failure: {failure}")
        };

        Assert.Equal(DefaultLocales.Spanish, profile.Code);
        Assert.Contains("ñ", profile.SpecialChars);
    }

    [Fact]
    public async Task ValidateActiveLanguageAsync_UnknownOrDisabledLanguage_ReturnsValidationFailure()
    {
        var validator = new TargetLanguageValidator(new FakeLanguageRegistry([SpanishProfile]));

        var outcome = await validator.ValidateActiveLanguageAsync("de");

        var failure = outcome switch
        {
            LanguageProfileDto => throw new Xunit.Sdk.XunitException("Expected validation failure."),
            DomainFailure f => f switch
            {
                ValidationFailure vf => vf,
                _ => throw new Xunit.Sdk.XunitException($"Expected ValidationFailure, got {f}")
            }
        };

        Assert.Equal(ContentErrorCodes.LanguageDisabled, failure.Code);
        Assert.Contains(FieldNames.TargetLanguage, failure.FieldErrors.Keys);
    }

    private sealed class FakeLanguageRegistry(IReadOnlyList<LanguageProfileDto> active) : ILanguageRegistryReader
    {
        public Task<IReadOnlyList<LanguageProfileDto>> GetActiveLanguagesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(active);

        public Task<LanguageProfileDto?> FindActiveByCodeAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(active.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase)));
    }
}
