using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Infrastructure;
using LangLab.Ai.Infrastructure.AgentFramework;
using LangLab.Ai.Infrastructure.Options;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Ai.Tests;

public sealed class AiOptionsTests
{
    [Theory]
    [InlineData("Ollama", "local")]
    [InlineData("AzureAI", "deployment")]
    [InlineData("OpenAI", "remote")]
    public async Task Model_and_embeddings_are_resolved_from_independent_sections(string provider, string expected)
    {
        using var config = new ConfigurationManager
        {
            ["AI:Provider"] = provider,
            ["AI:EmbeddingProvider"] = "Ollama",
            ["AI:Timeout"] = "300",
            ["AI:Retry:MaxRetries"] = "1",
            ["AI:Ollama:Endpoint"] = "http://localhost:11434/v1",
            ["AI:Ollama:Model"] = "local",
            ["AI:Ollama:EmbeddingModel"] = "embed",
            ["AI:Ollama:EmbeddingDimensions"] = "768",
            ["AI:AzureAI:Endpoint"] = "https://azure.example.invalid/",
            ["AI:AzureAI:Model"] = "deployment",
            ["AI:OpenAI:Endpoint"] = "https://openai.example.invalid/v1",
            ["AI:OpenAI:Model"] = "remote",
            ["AI:OpenAI:ApiKey"] = "test-key"
        };
        using var services = new ServiceCollection().AddLogging().AddAiModule(config).BuildServiceProvider();
        await ValidateOnStartAsync(services);
        var settings = services.GetRequiredService<IOptions<AiGatewayOptions>>().Value;
        Assert.Same(settings, services.GetRequiredService<IAiGatewayOptions>());
        Assert.Equal(expected, services.GetRequiredService<IAiModelResolver>().ResolveDefaultModel());
        Assert.Equal("embed", settings.Embeddings?.EmbeddingModel);
        Assert.Equal(300, settings.Timeout);
        Assert.Equal(1, settings.Retry.MaxRetries);
        Assert.NotNull(services.GetRequiredService<IChatClient>());
    }

    [Theory]
    [InlineData("AI:Provider", "unregistered", "AI:Provider")]
    [InlineData("AI:Provider", "OpenAI", "AI:OpenAI:ApiKey")]
    [InlineData("AI:EmbeddingProvider", "AzureAI", "AI:AzureAI:EmbeddingModel")]
    [InlineData("AI:Timeout", "-1", "AI:Timeout")]
    [InlineData("AI:Timeout", "5000000", "AI:Timeout")]
    [InlineData("AI:Retry:MaxRetries", "-1", "AI:Retry:MaxRetries")]
    [InlineData("AI:Retry:BaseDelayMs", "49", "AI:Retry:BaseDelayMs")]
    [InlineData("AI:Retry:MaxDelayMs", "200", "AI:Retry:MaxDelayMs")]
    [InlineData("AI:Retry:JitterFactor", "NaN", "AI:Retry:JitterFactor")]
    [InlineData("AI:TeamMonthlyTokenLimit", "300000", "AI:TeamMonthlyTokenLimit")]
    [InlineData("AI:DefaultMonthlySpendCapUsd", "-1", "AI:DefaultMonthlySpendCapUsd")]
    [InlineData("Knowledge:Provider", "unknown", "Knowledge:Provider")]
    [InlineData("Knowledge:Provider", "CosmosNoSql", "Knowledge:CosmosEndpoint")]
    [InlineData("Knowledge:CosmosEndpoint", "invalid", "Knowledge:CosmosEndpoint")]
    [InlineData("Knowledge:SyncInterval", "00:00:00", "Knowledge:SyncInterval")]
    [InlineData("Knowledge:SyncInterval", "50.00:00:00", "Knowledge:SyncInterval")]
    [InlineData("Knowledge:CollectionName", " ", "Knowledge:CollectionName")]
    [InlineData("Translation:CacheSeconds", "0", "Translation:CacheSeconds")]
    [InlineData("Translation:CacheSeconds", "86401", "Translation:CacheSeconds")]
    public async Task Invalid_settings_fail_before_a_provider_call(string key, string value, string expectedField)
    {
        using var config = new ConfigurationManager { [key] = value };
        using var services = new ServiceCollection().AddLogging().AddAiModule(config).BuildServiceProvider();
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => ValidateOnStartAsync(services));
        Assert.Contains(expectedField, error.Message);
    }

    [Fact]
    public async Task Shared_provider_reports_each_invalid_field_once_without_exposing_values()
    {
        using var config = new ConfigurationManager
        {
            ["AI:Provider"] = "OpenAI",
            ["AI:EmbeddingProvider"] = "OpenAI",
            ["AI:OpenAI:Endpoint"] = "http://example.invalid/?key=private-value",
            ["AI:OpenAI:ApiKey"] = "private-key",
            ["AI:OpenAI:EmbeddingDimensions"] = "0"
        };
        using var services = new ServiceCollection().AddLogging().AddAiModule(config).BuildServiceProvider();
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => ValidateOnStartAsync(services));
        Assert.Single(error.Failures, message => message.Contains("AI:OpenAI:Endpoint"));
        Assert.Contains("AI:OpenAI:Model", error.Message);
        Assert.Contains("AI:OpenAI:EmbeddingModel", error.Message);
        Assert.Contains("AI:OpenAI:EmbeddingDimensions", error.Message);
        Assert.DoesNotContain("private-", error.Message);
    }

    [Fact]
    public async Task Inactive_sections_are_optional_but_a_configured_google_project_requires_a_location()
    {
        using var config = new ConfigurationManager
        {
            ["AI:OpenAI:Endpoint"] = "invalid",
            ["Translation:Google:Location"] = ""
        };
        using var services = new ServiceCollection().AddLogging().AddAiModule(config).BuildServiceProvider();
        await ValidateOnStartAsync(services);

        config["Translation:Google:Project"] = "sample-project";
        using var configured = new ServiceCollection().AddLogging().AddAiModule(config).BuildServiceProvider();
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => ValidateOnStartAsync(configured));
        Assert.Contains("Translation:Google:Location", error.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(120)]
    [InlineData(300)]
    public void Compatible_client_honors_the_configured_timeout_or_preserves_the_sdk_default(int seconds)
    {
        var options = new AiGatewayOptions
        {
            Timeout = seconds
        };

        var client = new OpenAI.OpenAIClientOptions();
        AiClientRegistration.ConfigureTransport(client, options, chat: true);

        Assert.NotNull(client.RetryPolicy);
        Assert.Equal(seconds > 0 ? TimeSpan.FromSeconds(seconds) : (TimeSpan?)null, client.NetworkTimeout);
    }

    private static async Task ValidateOnStartAsync(IServiceProvider services) =>
        await services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None);
}
