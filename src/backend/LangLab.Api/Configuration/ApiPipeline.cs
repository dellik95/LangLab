using Microsoft.Extensions.Options;
using LangLab.Ai.Application;
using LangLab.Api.Endpoints;
using LangLab.Api.Health;
using LangLab.Api.Middleware;
using LangLab.Billing.Application;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Community.Application;
using LangLab.Content.Application;
using LangLab.Identity.Application;
using LangLab.Knowledge.Application;
using LangLab.Notifications.Application;
using LangLab.Placement.Application;
using LangLab.Speech.Application;
using LangLab.Translation.Application;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LangLab.Api.Configuration;

internal static class ApiPipeline
{
    internal const string TestingEnvironment = "Testing";
    private const string WebRootDirectory = "wwwroot";
    private const string IndexDocument = "index.html";
    private const string LocalePath = "/i18n";
    private const string LocaleCacheControl = "public, max-age=3600";
    private const string ApiPath = "/api";
    private const string HealthPath = "/health";
    private const string HubsPath = "/hubs";
    private const string HtmlContentType = "text/html; charset=utf-8";

    public static void ConfigurePipeline(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UseMiddleware<RequestTraceLoggingMiddleware>();
        app.UseExceptionHandler();

        var webRootPath = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, WebRootDirectory);
        var spaIndexPath = Path.Combine(webRootPath, IndexDocument);
        var hasSpaAssets = File.Exists(spaIndexPath);
        if (hasSpaAssets)
        {
            app.UseDefaultFiles();
            app.UseStaticFiles(new StaticFileOptions
            {
                OnPrepareResponse = ctx =>
                {
                    if (ctx.Context.Request.Path.StartsWithSegments(LocalePath, StringComparison.OrdinalIgnoreCase))
                    {
                        ctx.Context.Response.Headers.CacheControl = LocaleCacheControl;
                    }
                }
            });
        }

        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMiddleware<UserSessionMiddleware>();
        app.UseMiddleware<FeatureAccessMiddleware>();

        if (app.Environment.IsDevelopment()
            || app.Environment.IsEnvironment(TestingEnvironment)
            || app.Services.GetRequiredService<IOptions<ApiDocumentationOptions>>().Value.Enabled)
        {
            app.MapOpenApi();
        }
        MapHealth(app);
        MapModules(app);

        if (hasSpaAssets)
        {
            app.MapFallback(async context =>
            {
                if (context.Request.Path.StartsWithSegments(ApiPath, StringComparison.OrdinalIgnoreCase)
                    || context.Request.Path.StartsWithSegments(HealthPath, StringComparison.OrdinalIgnoreCase)
                    || context.Request.Path.StartsWithSegments(HubsPath, StringComparison.OrdinalIgnoreCase))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }

                context.Response.ContentType = HtmlContentType;
                await context.Response.SendFileAsync(spaIndexPath);
            });
        }
    }

    private static void MapHealth(WebApplication app)
    {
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
    }

    private static void MapModules(WebApplication app)
    {
        app.MapIdentityModule();
        app.MapNotificationsModule();
        app.MapContentModule();
        app.MapPlacementModule();
        app.MapSpeechModule();
        app.MapCommunityModule();
        app.MapAiModule();
        app.MapKnowledgeModule();
        app.MapTranslationModule();
        app.MapBillingModule();

        // Cross-module Host read-only composition endpoints (via *.Contracts only)
        app.MapAdminAnalyticsEndpoints();
        app.MapAdminSystemOpsEndpoints();
    }
}
