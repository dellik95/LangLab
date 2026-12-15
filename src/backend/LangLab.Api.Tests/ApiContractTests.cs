using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LangLab.Ai.Domain.Constants;
using LangLab.Api.Constants;
using LangLab.Api.Endpoints;
using LangLab.Api.Health;
using LangLab.Api.Http;
using LangLab.Api.Middleware;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Xunit;

namespace LangLab.Api.Tests;

public sealed class ApiContractTests
{
    [Fact]
    public async Task OpenApiEndpoint_ReturnsValidOpenApiDocument()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(ApiRoutes.OpenApiDocument);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(document.TryGetProperty("openapi", out _));
        Assert.True(document.TryGetProperty("paths", out _));
    }

    [Fact]
    public async Task ReadinessEndpoint_Returns503NamingFailingDependency_WhileLivenessRemains200()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    services.Configure<HealthCheckServiceOptions>(opts => opts.Registrations.Clear());
                    services.AddHealthChecks()
                        .AddCheck(
                            HealthStatusValues.DatabaseCheckName,
                            () => HealthCheckResult.Unhealthy("Simulated SQL outage"),
                            tags: [HealthStatusValues.ReadyTag]);
                });
            });

        using var client = factory.CreateClient();

        using var liveResponse = await client.GetAsync(ApiRoutes.HealthLive);
        Assert.Equal(HttpStatusCode.OK, liveResponse.StatusCode);

        using var readyResponse = await client.GetAsync(ApiRoutes.HealthReady);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, readyResponse.StatusCode);

        var body = await readyResponse.Content.ReadFromJsonAsync<ReadinessHealthResponse>();
        Assert.NotNull(body);
        Assert.Equal(HealthStatusValues.Unhealthy, body.Status);
        Assert.Contains(body.Dependencies, d => d.Name == HealthStatusValues.DatabaseCheckName && d.Status == HealthStatusValues.Unhealthy);
    }

    [Fact]
    public async Task RequestTraceLoggingMiddleware_CorrelatesResponseTraceIdWithLogEntry()
    {
        var logCollector = new InMemoryLoggerProvider();
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureLogging(logging => logging.AddProvider(logCollector));
            });

        using var client = factory.CreateClient();
        using var response = await client.GetAsync(ApiRoutes.HealthLive);

        Assert.True(response.Headers.TryGetValues(ApiHeaders.TraceId, out var traceIds));
        var traceId = Assert.Single(traceIds);
        Assert.False(string.IsNullOrWhiteSpace(traceId));

        Assert.Contains(
            logCollector.Messages,
            m => m.Contains(traceId, StringComparison.Ordinal) && m.Contains(ApiRoutes.HealthLive, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(AiErrorCodes.SchemaValidationFailed, StatusCodes.Status502BadGateway)]
    [InlineData(AiErrorCodes.OutputTruncated, StatusCodes.Status502BadGateway)]
    [InlineData(AiErrorCodes.ProviderUnavailable, StatusCodes.Status503ServiceUnavailable)]
    [InlineData(AiErrorCodes.TranslationUnavailable, StatusCodes.Status503ServiceUnavailable)]
    [InlineData(AiErrorCodes.TranslationProviderUnavailable, StatusCodes.Status503ServiceUnavailable)]
    [InlineData(AiErrorCodes.ProviderTimeout, StatusCodes.Status504GatewayTimeout)]
    [InlineData(AiErrorCodes.InvalidCachedResult, StatusCodes.Status500InternalServerError)]
    public async Task OutcomeMapper_DistinguishesUpstreamFailuresFromInternalErrors(string code, int expectedStatus)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = new MemoryStream();
        DomainFailure failure = new UnexpectedFailure(code, "Request failed.");
        await failure.ToProblemResult(context).ExecuteAsync(context);

        Assert.Equal(expectedStatus, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        var problem = await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body);
        Assert.Equal(expectedStatus, problem.GetProperty("status").GetInt32());
        Assert.Equal(code, problem.GetProperty(ProblemDetailsConstants.CodeExtension).GetString());
        Assert.True(problem.TryGetProperty(ProblemDetailsConstants.TraceIdExtension, out _));
    }

    [Fact]
    public async Task OutcomeMapper_ProducesRfc7807ProblemDetailsFor400And409()
    {
        var services = new ServiceCollection().AddLogging().BuildServiceProvider();

        var validationContext = new DefaultHttpContext { RequestServices = services };
        validationContext.Response.Body = new MemoryStream();
        DomainFailure validationFailure = ValidationFailure.ForField(FieldNames.Email, "Invalid email", ErrorCodes.InvalidEmail);
        await validationFailure.ToProblemResult(validationContext).ExecuteAsync(validationContext);

        Assert.Equal(StatusCodes.Status400BadRequest, validationContext.Response.StatusCode);
        validationContext.Response.Body.Position = 0;
        var badRequestDoc = await JsonSerializer.DeserializeAsync<JsonElement>(validationContext.Response.Body);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequestDoc.GetProperty("status").GetInt32());
        Assert.Equal(ProblemDetailsConstants.ValidationType, badRequestDoc.GetProperty("type").GetString());
        Assert.True(badRequestDoc.TryGetProperty(ProblemDetailsConstants.TraceIdExtension, out _));
        Assert.True(badRequestDoc.GetProperty(ProblemDetailsConstants.ErrorsExtension).TryGetProperty(FieldNames.Email, out _));

        var conflictContext = new DefaultHttpContext { RequestServices = services };
        conflictContext.Response.Body = new MemoryStream();
        DomainFailure conflictFailure = new ConflictFailure(ErrorCodes.Conflict, "Version mismatch");
        await conflictFailure.ToProblemResult(conflictContext).ExecuteAsync(conflictContext);

        Assert.Equal(StatusCodes.Status409Conflict, conflictContext.Response.StatusCode);
        conflictContext.Response.Body.Position = 0;
        var conflictDoc = await JsonSerializer.DeserializeAsync<JsonElement>(conflictContext.Response.Body);
        Assert.Equal(StatusCodes.Status409Conflict, conflictDoc.GetProperty("status").GetInt32());
        Assert.Equal(ProblemDetailsConstants.ConflictType, conflictDoc.GetProperty("type").GetString());
        Assert.True(conflictDoc.TryGetProperty(ProblemDetailsConstants.TraceIdExtension, out _));
    }

    [Fact]
    public async Task PublicAuthEndpoints_EnforceRateLimitAndReturn429WithRetryAfter()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        [$"{RateLimitPolicies.SectionName}:AuthPermitLimit"] = "2",
                        [$"{RateLimitPolicies.SectionName}:AuthWindowSeconds"] = "60"
                    });
                });
            });

        using var client = factory.CreateClient();
        var invalidPayload = new { email = "", password = "" };

        using var r1 = await client.PostAsJsonAsync(AuthEndpoints.LoginRoute, invalidPayload);
        using var r2 = await client.PostAsJsonAsync(AuthEndpoints.LoginRoute, invalidPayload);
        using var r3 = await client.PostAsJsonAsync(AuthEndpoints.LoginRoute, invalidPayload);

        Assert.Equal(HttpStatusCode.BadRequest, r1.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, r2.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, r3.StatusCode);
        Assert.True(r3.Headers.Contains(ApiHeaders.RetryAfter));

        var problem = await r3.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(ErrorCodes.RateLimited, problem.GetProperty(ProblemDetailsConstants.CodeExtension).GetString());
        Assert.True(problem.TryGetProperty(ProblemDetailsConstants.TraceIdExtension, out _));
    }

    private sealed class InMemoryLoggerProvider : ILoggerProvider
    {
        public ConcurrentBag<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CollectorLogger(Messages);

        public void Dispose() { }

        private sealed class CollectorLogger(ConcurrentBag<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                messages.Add(formatter(state, exception));
            }
        }
    }
}
