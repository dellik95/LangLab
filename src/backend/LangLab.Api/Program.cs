using System.Net;
using System.Text.Json.Serialization;
using LangLab.Ai.Infrastructure;
using LangLab.Api.Analytics;
using LangLab.Api.Constants;
using LangLab.Api.Endpoints;
using LangLab.Api.Health;
using LangLab.Api.Hubs;
using LangLab.Api.Middleware;
using LangLab.Api.Notifications;
using LangLab.Api.Privacy;
using LangLab.Api.Speech;
using LangLab.Api.Telemetry;
using LangLab.Billing.Infrastructure;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Infrastructure;
using LangLab.Content.Infrastructure;
using LangLab.Content.Application.Placement;
using LangLab.Identity.Infrastructure;
using LangLab.Identity.Infrastructure.Security;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

var jwtSigningKey = builder.Configuration[$"{JwtOptions.SectionName}:SigningKey"];
if (!builder.Environment.IsDevelopment()
    && !builder.Environment.IsEnvironment("Testing")
    && (string.IsNullOrWhiteSpace(jwtSigningKey)
        || string.Equals(jwtSigningKey, JwtOptions.DefaultDevSigningKey, StringComparison.Ordinal)
        || jwtSigningKey.Length < 32))
{
    throw new InvalidOperationException(
        "Jwt:SigningKey must be configured with a strong secret (>= 32 characters) outside Development/Testing environments.");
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
builder.Services.AddScoped<IPlacementAssessor, OnboardingPlacementAssessor>();
builder.Services.AddBillingModule(builder.Configuration);
builder.Services.AddHostedService<ReminderDispatchHostedService>();

builder.Services.AddOpenApi();
builder.Services.AddSignalR();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddLangLabRateLimiting(builder.Configuration);
builder.Services.AddLangLabSpeech(builder.Configuration);
builder.Services.AddLangLabTelemetry(builder.Configuration);
builder.Services.AddScoped<PrivacyDataRequestService>();
builder.Services.AddScoped<AdminAnalyticsService>();

builder.Services.AddHealthChecks()
    .AddCheck<DatabaseReadinessHealthCheck>(
        HealthStatusValues.DatabaseCheckName,
        tags: [HealthStatusValues.ReadyTag]);

var app = builder.Build();

app.UseForwardedHeaders();
app.UseMiddleware<RequestTraceLoggingMiddleware>();
app.UseExceptionHandler();

var webRootPath = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
var spaIndexPath = Path.Combine(webRootPath, "index.html");
var hasSpaAssets = File.Exists(spaIndexPath);
if (hasSpaAssets)
{
    app.UseDefaultFiles();
    app.UseStaticFiles(new StaticFileOptions
    {
        OnPrepareResponse = ctx =>
        {
            if (ctx.Context.Request.Path.StartsWithSegments("/i18n", StringComparison.OrdinalIgnoreCase))
            {
                ctx.Context.Response.Headers.CacheControl = "public, max-age=3600";
            }
        }
    });
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment()
    || app.Environment.IsEnvironment("Testing")
    || builder.Configuration.GetValue<bool>("OpenApi:Enabled"))
{
    app.MapOpenApi();
}

app.MapGet(ApiRoutes.HealthLive, (IClock clock) => Results.Ok(new HealthResponse(
    HealthStatusValues.Healthy,
    clock.UtcNow)))
.WithName(nameof(ApiRoutes.HealthLive))
.WithTags(ApiTags.Health);

app.MapGet(ApiRoutes.HealthReady, async (HealthCheckService healthCheckService, IClock clock, CancellationToken ct) =>
{
    var report = await healthCheckService.CheckHealthAsync(
        check => check.Tags.Contains(HealthStatusValues.ReadyTag),
        ct);

    var dependencies = report.Entries
        .Select(entry => new DependencyHealthEntry(
            entry.Key,
            entry.Value.Status.ToString(),
            entry.Value.Description))
        .ToArray();

    var payload = new ReadinessHealthResponse(report.Status.ToString(), clock.UtcNow, dependencies);
    var statusCode = report.Status == HealthStatus.Healthy
        ? StatusCodes.Status200OK
        : StatusCodes.Status503ServiceUnavailable;

    return Results.Json(payload, statusCode: statusCode);
})
.WithName(nameof(ApiRoutes.HealthReady))
.WithTags(ApiTags.Health);

app.MapLanguageEndpoints();
app.MapCatalogEndpoints();
app.MapProgressEndpoints();
app.MapPracticeEndpoints();
app.MapVocabularyEndpoints();
app.MapGrammarEndpoints();
app.MapGamificationEndpoints();
app.MapPlacementEndpoints();
app.MapAiEndpoints();
app.MapHub<AiTutorHub>(AiTutorHub.HubRoute);
app.MapSpeechEndpoints();
app.MapAuthEndpoints();
app.MapSessionEndpoints();
app.MapProfileEndpoints();
app.MapPrivacyEndpoints();
app.MapAdminUserEndpoints();
app.MapAdminAnalyticsEndpoints();
app.MapAdminAiEndpoints();
app.MapAdminCourseEndpoints();
app.MapAdminModuleEndpoints();
app.MapAdminLessonEndpoints();
app.MapAdminExerciseEndpoints();
app.MapAdminMediaEndpoints();
app.MapAdminContentOpsEndpoints();
app.MapAdminCourseStudioEndpoints();
app.MapAdminTaxonomyEndpoints();
app.MapAiRagWorkflowEndpoints();
app.MapTeamEndpoints();
app.MapLeaderboardEndpoints();
app.MapMfaAndExternalAuthEndpoints();
app.MapAdminSystemOpsEndpoints();
app.MapOfflineEndpoints();
app.MapBillingEndpoints();
app.MapNotificationEndpoints();
app.MapPublicDemoEndpoints();

if (hasSpaAssets)
{
    app.MapFallback(async context =>
    {
        if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
            || context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase)
            || context.Request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.SendFileAsync(spaIndexPath);
    });
}

app.Run();

public partial class Program;
