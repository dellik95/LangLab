using System.Net;
using System.Text.Json.Serialization;
using LangLab.Ai.Infrastructure;
using LangLab.Api.Analytics;
using LangLab.Api.Configuration;
using LangLab.Api.Constants;
using LangLab.Api.Endpoints;
using LangLab.Api.Health;
using LangLab.Api.Hubs;
using LangLab.Api.Middleware;
using LangLab.Api.Notifications;
using LangLab.Api.Telemetry;
using LangLab.Billing.Infrastructure;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Infrastructure;
using LangLab.Content.Infrastructure;
using LangLab.Identity.Infrastructure;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddDockerSecrets();

const int MinimumSigningKeyLength = 32;
var jwtSigningKey = builder.Configuration[$"{JwtOptions.SectionName}:SigningKey"];
if (!builder.Environment.IsDevelopment()
    && !builder.Environment.IsEnvironment(ApiPipeline.TestingEnvironment)
    && (string.IsNullOrWhiteSpace(jwtSigningKey)
        || string.Equals(jwtSigningKey, JwtOptions.DefaultDevSigningKey, StringComparison.Ordinal)
        || jwtSigningKey.Length < MinimumSigningKeyLength))
{
    throw new InvalidOperationException(
        $"Jwt:SigningKey must be configured with a strong secret (>= {MinimumSigningKeyLength} characters) outside Development/Testing environments.");
}

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    // Trust private RFC 1918 & CGNAT proxy ranges (Azure Container Apps Envoy ingress / local Docker)
    // instead of trusting arbitrary public X-Forwarded-For headers from the open internet.
    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("10.0.0.0"), 8));
    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("172.16.0.0"), 12));
    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("192.168.0.0"), 16));
    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("100.64.0.0"), 10));
});

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddMemoryCache();
builder.Services.AddBuildingBlocksInfrastructure(configureOpenTelemetry: false);
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddContentModule(builder.Configuration);
builder.Services.AddAiModule(builder.Configuration);
builder.Services.AddBillingModule(builder.Configuration);
builder.Services.AddHostedService<ReminderDispatchHostedService>();

builder.Services.AddOpenApi();
builder.Services.AddSignalR();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddLangLabRateLimiting(builder.Configuration);
builder.Services.AddLangLabTelemetry(builder.Configuration);
builder.Services.AddScoped<AdminAnalyticsService>();
builder.Services.AddScoped<SystemOperationsReader>();
builder.Services.AddScoped<OptionalDependencyChecks>();

builder.Services.AddHealthChecks()
    .AddCheck<DatabaseReadinessHealthCheck>(
        HealthStatusValues.DatabaseCheckName,
        tags: [HealthStatusValues.ReadyTag]);

var app = builder.Build();

app.ConfigurePipeline();
app.Run();

public partial class Program;
