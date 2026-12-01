using System.Text.Json.Serialization;
using LangLab.Ai.Infrastructure;
using LangLab.Api.Constants;
using LangLab.Api.Endpoints;
using LangLab.Api.Health;
using LangLab.Api.Middleware;
using LangLab.Api.Privacy;
using LangLab.Api.Speech;
using LangLab.Api.Telemetry;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Infrastructure;
using LangLab.Content.Infrastructure;
using LangLab.Identity.Infrastructure;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddMemoryCache();
builder.Services.AddBuildingBlocksInfrastructure();
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddContentModule(builder.Configuration);
builder.Services.AddAiModule(builder.Configuration);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddLangLabRateLimiting(builder.Configuration);
builder.Services.AddLangLabSpeech(builder.Configuration);
builder.Services.AddLangLabTelemetry(builder.Configuration);
builder.Services.AddScoped<PrivacyDataRequestService>();

builder.Services.AddHealthChecks()
    .AddCheck<DatabaseReadinessHealthCheck>(
        HealthStatusValues.DatabaseCheckName,
        tags: [HealthStatusValues.ReadyTag]);

var app = builder.Build();

app.UseMiddleware<RequestTraceLoggingMiddleware>();
app.UseExceptionHandler();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi();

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
app.MapAiEndpoints();
app.MapSpeechEndpoints();
app.MapAuthEndpoints();
app.MapProfileEndpoints();
app.MapPrivacyEndpoints();
app.MapAdminUserEndpoints();
app.MapAdminCourseEndpoints();
app.MapAdminModuleEndpoints();
app.MapAdminLessonEndpoints();
app.MapAdminExerciseEndpoints();

app.Run();

public partial class Program;
