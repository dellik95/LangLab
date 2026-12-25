using LangLab.Knowledge.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace LangLab.Knowledge.Tests;

public sealed class KnowledgeOptionsTests
{
    [Theory]
    [InlineData("Knowledge:Provider", "unknown", "Knowledge:Provider")]
    [InlineData("Knowledge:Provider", "CosmosNoSql", "Knowledge:CosmosEndpoint")]
    [InlineData("Knowledge:CosmosEndpoint", "invalid", "Knowledge:CosmosEndpoint")]
    [InlineData("Knowledge:SyncInterval", "00:00:00", "Knowledge:SyncInterval")]
    [InlineData("Knowledge:SyncInterval", "50.00:00:00", "Knowledge:SyncInterval")]
    [InlineData("Knowledge:CollectionName", " ", "Knowledge:CollectionName")]
    public async Task Invalid_settings_fail_on_startup(string key, string value, string expectedField)
    {
        using var config = new ConfigurationManager { [key] = value };
        using var services = new ServiceCollection().AddLogging().AddKnowledgeModule(config).BuildServiceProvider();
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() =>
            services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None));
        Assert.Contains(expectedField, error.Message);
    }
}
