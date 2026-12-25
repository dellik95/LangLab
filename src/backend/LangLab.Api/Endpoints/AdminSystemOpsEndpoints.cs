using LangLab.Api.Health;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AdminSystemOpsEndpoints
{
    public const string HealthRoute = "/api/admin/system/health";
    public const string StorageRoute = "/api/admin/system/storage";

    public static IEndpointRouteBuilder MapAdminSystemOpsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(HealthRoute, (SystemOperationsReader reader, CancellationToken ct) => reader.GetHealthAsync(ct))
            .RequireAuthorization(AuthorizationPolicies.SupportRead)
            .WithTags(ApiTags.AdminAnalytics);

        app.MapGet(StorageRoute, (SystemOperationsReader reader, CancellationToken ct) => reader.GetStorageAsync(ct))
            .RequireAuthorization(AuthorizationPolicies.SupportRead)
            .WithTags(ApiTags.AdminAnalytics);

        return app;
    }
}
