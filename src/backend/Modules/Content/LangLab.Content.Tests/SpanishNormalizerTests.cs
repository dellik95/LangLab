using System.Text;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Domain.Normalization;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class SpanishNormalizerTests
{
    private readonly SpanishTextNormalizer _normalizer = new();

    [Theory]
    [InlineData("Buenos días", "Buenos días", AccentPolicy.Strict, true, false)]
    [InlineData("  BUENOS   DÍAS  ", "buenos días", AccentPolicy.Strict, true, false)]
    [InlineData("Buenos dias", "Buenos días", AccentPolicy.Lenient, true, true)]
    [InlineData("Buenos dias", "Buenos días", AccentPolicy.Strict, false, false)]
    [InlineData("Como estas", "¿Cómo estás?", AccentPolicy.Lenient, true, true)]
    [InlineData("Cómo estás?", "¿Cómo estás?", AccentPolicy.Strict, true, false)]
    [InlineData("pinguino", "pingüino", AccentPolicy.Lenient, true, true)]
    [InlineData("pinguino", "pingüino", AccentPolicy.Strict, false, false)]
    // CRITICAL #112 rule: ñ is NEVER equivalent to n even in Lenient mode!
    [InlineData("Espana", "España", AccentPolicy.Lenient, false, false)]
    [InlineData("ano", "año", AccentPolicy.Lenient, false, false)]
    [InlineData("espanol", "español", AccentPolicy.Lenient, false, false)]
    [InlineData("España", "España", AccentPolicy.Strict, true, false)]
    public void Compare_RespectsSpanishAccentsPunctuationAndStrictEnye(
        string submitted,
        string expected,
        AccentPolicy policy,
        bool expectedMatch,
        bool expectedAccentWarning)
    {
        var result = _normalizer.Compare(submitted, expected, policy);
        Assert.Equal(expectedMatch, result.IsMatch);
        Assert.Equal(expectedAccentWarning, result.AccentWarning);
    }

    [Fact]
    public void Compare_NormalizesUnicodeNfdToNfcEquivalently()
    {
        var nfdSubmitted = "España".Normalize(NormalizationForm.FormD);
        var nfcExpected = "España".Normalize(NormalizationForm.FormC);

        var result = _normalizer.Compare(nfdSubmitted, nfcExpected, AccentPolicy.Strict);
        Assert.True(result.IsMatch);
        Assert.False(result.AccentWarning);
    }

    [Fact]
    public void Registry_AllowsPluggingAdditionalLanguageNormalizersWithoutChangingGrader()
    {
        var custom = new StubNormalizer("fr");
        var registry = new LanguageNormalizerRegistry([new SpanishTextNormalizer(), custom]);

        Assert.Same(custom, registry.Resolve("fr"));
        Assert.IsType<SpanishTextNormalizer>(registry.Resolve("es"));
        Assert.IsType<DefaultTextNormalizer>(registry.Resolve("de"));
    }

    private sealed class StubNormalizer(string code) : ITextNormalizer
    {
        public string LanguageCode => code;
        public string Normalize(string input) => input.Trim().ToLowerInvariant();
        public TextComparisonResult Compare(string submitted, string expected, AccentPolicy policy) =>
            new(Normalize(submitted) == Normalize(expected), false);
    }
}
