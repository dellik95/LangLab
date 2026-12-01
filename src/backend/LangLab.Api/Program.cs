using LangLab.Api.Constants;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Infrastructure;
using LangLab.Content.Infrastructure;
using LangLab.Identity.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddBuildingBlocksInfrastructure();
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddContentModule(builder.Configuration);

var app = builder.Build();

app.MapGet(ApiRoutes.HealthLive, (IClock clock) => Results.Ok(new HealthResponse(
    HealthStatusValues.Healthy,
    clock.UtcNow)))
.WithName(nameof(ApiRoutes.HealthLive))
.WithTags(ApiTags.Health);

app.Run();

public sealed record HealthResponse(string Status, DateTimeOffset TimestampUtc);

public partial class Program;
