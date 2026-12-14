using LangLab.Billing.Application;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class BillingPortTests
{
    [Fact]
    public void Billing_ports_share_one_unit_of_work_only_within_their_scope()
    {
        using var host = new WebApplicationFactory<Program>();
        using var a = host.Services.CreateScope();
        using var b = host.Services.CreateScope();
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
