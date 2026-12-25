using LangLab.Billing.Contracts;
using LangLab.Speech.Application.Features.Synthesis;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class ModuleOptionsTests
{
    [Theory]
    [InlineData("Speech:Provider", "AzureSpeech", "Speech")]
    [InlineData("Speech:Provider", "OpenAiCompatible", "Speech")]
    [InlineData("Smtp:Port", "0", "Smtp")]
    [InlineData("RateLimiting:DemoWindowSeconds", "0", "RateLimiting")]
    [InlineData("Jwt:AccessTokenMinutes", "0", "JWT")]
    [InlineData("Oidc:Google:ClientId", "missing-pair", "Google")]
    [InlineData("Privacy:Retention:BatchSize", "0", "Privacy")]
    [InlineData("Billing:MonthlyTokensPerAgent:Pro", "0", "Billing")]
    [InlineData("Billing:MonthlyTranslationCharacters:Pro", "0", "Billing")]
    [InlineData("Translation:MonthlyCharacterLimit", "0", "Translation")]
    [InlineData("AI:SpeechAnalysis:Endpoint", "https://example.com/audio", "SpeechAnalysis")]
    [InlineData("AI:SpeechAnalysis:TimeoutSeconds", "0", "SpeechAnalysis")]
    [InlineData("Media:LocalStoragePath", " ", "Media")]
    [InlineData("CatalogCache:SnapshotSeconds", "0", "Cache")]
    public async Task Active_invalid_options_fail_on_start_without_disclosing_credentials(string key, string value, string detail)
    {
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("AI:Provider", "Mock")
                // A developer's configured credentials must not complete the invalid provider settings.
                .UseSetting("Speech:Provider", "Disabled")
                .UseSetting("Speech:Endpoint", string.Empty)
                .UseSetting("Speech:AzureKey", string.Empty)
                .UseSetting("Oidc:Google:ClientId", string.Empty)
                .UseSetting("Oidc:Google:ClientSecret", string.Empty)
                .UseSetting(key, value));
        var error = Assert.Throws<OptionsValidationException>(() => app.CreateClient());
        Assert.Contains(detail, error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("missing-pair", error.Message);
    }

    [Fact]
    public async Task Disabled_speech_ignores_unused_endpoint_and_billing_has_one_quota_source()
    {
        await using var app = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.UseSetting("AI:Provider", "Mock").UseSetting("Speech:Provider", "Disabled")
                .UseSetting("Speech:Endpoint", "invalid").UseSetting("Billing:MonthlyTokensPerAgent:Pro", "1234"));
        var services = app.Services;
        Assert.False(services.GetRequiredService<IOptions<SpeechOptions>>().Value.IsConfigured);
        var translations = services.GetRequiredService<TranslationLimits>();
        Assert.Equal(5000, translations.ForPlan("free"));
        Assert.Equal(50_000, translations.ForPlan("pro"));
        Assert.Equal(150_000, translations.ForPlan("ultra"));
        Assert.Equal(250_000, translations.ForPlan("team"));
        var limits = services.GetRequiredService<PlanTokenLimits>();
        Assert.Same(limits, services.GetRequiredService<IOptions<PlanTokenLimits>>().Value);
        Assert.Equal(0, limits.MonthlyTokensPerAgent("free"));
        Assert.Equal(1234, limits.MonthlyTokensPerAgent("pro"));
        Assert.Equal(300_000, limits.MonthlyTokensPerAgent("ultra"));
        Assert.Equal(500_000, limits.MonthlyTokensPerAgent("team"));
    }
}
