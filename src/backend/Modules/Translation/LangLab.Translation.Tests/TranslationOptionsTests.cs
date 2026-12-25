using LangLab.Translation.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Translation.Tests;

public sealed class TranslationOptionsTests
{
    [Theory]
    [InlineData("Translation:CacheSeconds", "0", "Translation:CacheSeconds")]
    [InlineData("Translation:CacheSeconds", "86401", "Translation:CacheSeconds")]
    public async Task Invalid_settings_fail_before_a_provider_call(string key, string value, string expectedField)
    {
        using var config = new ConfigurationManager { [key] = value };
        using var services = new ServiceCollection().AddLogging().AddTranslationModule(config).BuildServiceProvider();
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => ValidateOnStartAsync(services));
        Assert.Contains(expectedField, error.Message);
    }

    [Fact]
    public async Task Inactive_google_section_is_optional_but_a_configured_project_requires_a_location()
    {
        using var config = new ConfigurationManager
        {
            ["Translation:Google:Location"] = ""
        };
        using var services = new ServiceCollection().AddLogging().AddTranslationModule(config).BuildServiceProvider();
        await ValidateOnStartAsync(services);

        config["Translation:Google:Project"] = "sample-project";
        using var configured = new ServiceCollection().AddLogging().AddTranslationModule(config).BuildServiceProvider();
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => ValidateOnStartAsync(configured));
        Assert.Contains("Translation:Google:Location", error.Message);
    }

    private static async Task ValidateOnStartAsync(IServiceProvider services) =>
        await services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None);
}
