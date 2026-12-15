using LangLab.Billing.Application;
using LangLab.Billing.Infrastructure;
using LangLab.BuildingBlocks.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class BillingPortTests
{
    [Fact]
    public void Billing_ports_share_one_unit_of_work_only_within_their_scope()
    {
        // Resolving scoped ports must not start unrelated background jobs or connect to a database.
        using var services = new ServiceCollection()
            .AddLogging()
            .AddBuildingBlocksInfrastructure(configureOpenTelemetry: false)
            .AddBillingModule(new ConfigurationBuilder().Build())
            .BuildServiceProvider(validateScopes: true);
        using var a = services.CreateScope();
        using var b = services.CreateScope();
        var store = a.ServiceProvider.GetRequiredService<IBillingRepository>();
        var ports = typeof(IBillingRepository).GetInterfaces();
        Assert.NotEmpty(ports);
        foreach (var port in ports)
        {
            Assert.Same(store, a.ServiceProvider.GetRequiredService(port));
            Assert.NotSame(store, b.ServiceProvider.GetRequiredService(port));
        }
    }
}
