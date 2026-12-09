using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using Xunit;

namespace LangLab.Content.Tests;

public sealed class ValueObjectsTests
{
    [Theory]
    [InlineData("es", DefaultLocales.Spanish)]
    [InlineData("ES-es", DefaultLocales.SpanishSpain)]
    [InlineData("es-419", "es-419")]
    [InlineData("uk", DefaultLocales.Ukrainian)]
    public void LanguageCode_Create_NormalizesBcp47(string input, string expected)
    {
        var outcome = LanguageCode.Create(input);

        var code = outcome switch
        {
            LanguageCode value => value,
            DomainFailure failure => throw new Xunit.Sdk.XunitException($"Unexpected failure: {failure}")
        };

        Assert.Equal(expected, code.Value);
    }

    [Fact]
    public void Level_Create_PreservesScaleAndCode()
    {
        var outcome = Level.Create("cefr", "a2");

        var level = outcome switch
        {
            Level value => value,
            DomainFailure failure => throw new Xunit.Sdk.XunitException($"Unexpected failure: {failure}")
        };

        Assert.Equal(DefaultLocales.CefrScale, level.Scale);
        Assert.Equal("A2", level.Code);
    }

    [Fact]
    public void Slug_Create_ValidatesKebabCase()
    {
        Assert.True(Slug.Create("spanish-a1-basics") is Slug);
        Assert.True(Slug.Create("Invalid Slug!") is DomainFailure);
    }
}
