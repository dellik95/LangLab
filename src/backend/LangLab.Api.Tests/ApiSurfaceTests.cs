using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LangLab.BuildingBlocks.Presentation.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class ApiSurfaceTests
{
    private const string Baseline = "ApiSurface.tsv";
    private const string Captured = "ApiSurface.actual.tsv";

    [Fact]
    public async Task Published_routes_access_limits_and_OpenAPI_match_the_reviewed_contract()
    {
        await using var app = new WebApplicationFactory<Program>();
        using var client = app.CreateClient();
        using var doc = JsonDocument.Parse(await client.GetStringAsync(ApiRoutes.OpenApiDocument));
        var routes = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [])
                .Select(method => Describe(endpoint, method))).Order(StringComparer.Ordinal).ToList();
        Assert.NotEmpty(routes);
        var operations = doc.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(op => Describe(path.Name, op)))
            .Order(StringComparer.Ordinal).ToArray();
        Assert.NotEmpty(operations);
        var schemas = doc.RootElement.GetProperty("components").GetProperty("schemas").EnumerateObject()
            .Select(s => $"schema\t{s.Name}\t{Digest(s.Value)}").Order(StringComparer.Ordinal);
        var rows = new[] { "source\tmethod\tpath\tname\taccess\tlimit\tbody\tresponses" }
            .Concat(routes).Concat(operations).Concat(schemas).ToArray();
        await File.WriteAllLinesAsync(Path.Combine(AppContext.BaseDirectory, Captured), rows);
        var expected = await File.ReadAllLinesAsync(Path.Combine(AppContext.BaseDirectory, Baseline));
        Assert.Equal(expected, rows);
    }

    private static string Describe(RouteEndpoint endpoint, string method)
    {
        var metadata = endpoint.Metadata;
        var access = metadata.GetMetadata<IAllowAnonymous>() is not null ? "anonymous" :
            string.Join(',', metadata.GetOrderedMetadata<IAuthorizeData>()
                .Select(x => $"{x.Policy ?? "authenticated"}|{x.Roles}|{x.AuthenticationSchemes}"));
        var limit = metadata.GetMetadata<DisableRateLimitingAttribute>() is not null ? "disabled" :
            metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
        var body = metadata.GetMetadata<IAcceptsMetadata>()?.RequestType?.Name;
        return string.Join('\t', "route", method, endpoint.RoutePattern.RawText,
            metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName, access, limit, body, "-");
    }

    private static string Describe(string path, JsonProperty operation)
    {
        var op = operation.Value;
        var name = op.TryGetProperty("operationId", out var id) ? id.GetString() : null;
        var body = op.TryGetProperty("requestBody", out var request) ? Digest(request) : "-";
        var statuses = op.TryGetProperty("responses", out var responses)
            ? string.Join(',', responses.EnumerateObject().Select(x => x.Name).Order(StringComparer.Ordinal)) : "-";
        return string.Join('\t', "openapi", operation.Name.ToUpperInvariant(), path, name, "-", "-", body,
            $"{statuses}|{Digest(op)}");
    }

    private static string Digest(JsonElement value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));
}
