using LangLab.Api.Health;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.SystemOps;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AdminSystemOpsEndpoints
{
    public const string HealthRoute = "/api/admin/system/health";
    public const string StorageRoute = "/api/admin/system/storage";
    public const string JobsRoute = "/api/admin/system/jobs";
    public const string RetryJobRoute = "/api/admin/system/jobs/{id:guid}/retry";
    public const string SettingsRoute = "/api/admin/system/settings";
    public const string SettingByKeyRoute = "/api/admin/system/settings/{key}";
    public const string FeatureFlagsRoute = "/api/admin/system/feature-flags";
    public const string FeatureFlagByKeyRoute = "/api/admin/system/feature-flags/{key}";
    public const string AuditRoute = "/api/admin/system/audit";

    public static IEndpointRouteBuilder MapAdminSystemOpsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(HealthRoute, (SystemOperationsReader reader, CancellationToken ct) => reader.GetHealthAsync(ct))
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapGet(StorageRoute, (SystemOperationsReader reader, CancellationToken ct) => reader.GetStorageAsync(ct))
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapGet(JobsRoute, async (int? limit, ListSystemJobsCommandHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(limit ?? 30, ct)))
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapPost(RetryJobRoute, async (
            Guid id,
            ICurrentUser currentUser,
            RetryJobCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(id, actorId, ApiOutcomeMapper.ResolveTraceId(httpContext), ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapGet(SettingsRoute, async (ListSettingsCommandHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapPatch(SettingByKeyRoute, async (
            string key,
            UpdateSystemSettingRequest request,
            ICurrentUser currentUser,
            UpdateSettingCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(key, request, actorId, ApiOutcomeMapper.ResolveTraceId(httpContext), ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapGet(FeatureFlagsRoute, async (ListFeatureFlagsCommandHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapPatch(FeatureFlagByKeyRoute, async (
            string key,
            UpdateFeatureFlagRequest request,
            ICurrentUser currentUser,
            UpdateFeatureFlagCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } actorId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(key, request, actorId, ApiOutcomeMapper.ResolveTraceId(httpContext), ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapGet(AuditRoute, async (
            string? traceId,
            string? action,
            int? limit,
            IIdentityOperations identity,
            CancellationToken ct) =>
        {
            return Results.Ok(await identity.SearchAuditAsync(traceId, action, limit, ct));
        })
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        return app;
    }

}
