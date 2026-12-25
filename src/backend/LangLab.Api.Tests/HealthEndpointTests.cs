using System.Net;
using System.Net.Http.Json;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Api.Health;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class HealthEndpointTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task GetHealthLive_Returns200WithoutDatabaseConnection()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(ApiRoutes.HealthLive);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<HealthResponse>();
        Assert.NotNull(body);
        Assert.Equal(HealthStatusValues.Healthy, body.Status);
    }
}
