using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Offline;

namespace LangLab.Api.Endpoints;

public static class OfflineEndpoints
{
    public const string CourseManifestRoute = "/api/me/offline/courses/{courseId:guid}/manifest";
    public const string SyncRoute = "/api/me/offline/sync";

    public static IEndpointRouteBuilder MapOfflineEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(CourseManifestRoute, async (
            Guid courseId,
            ICurrentUser currentUser,
            IEntitlementChecker entitlements,
            OfflineSyncHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var hasAll = (await entitlements.CheckAsync(userId, EntitlementKeys.CoursesAllLevels, ct)).IsAllowed;
            var outcome = await handler.GetCourseManifestAsync(userId, courseId, hasAll, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .RequireEntitlement(EntitlementKeys.MobileOffline)
        .WithTags(ApiTags.Catalog);

        app.MapPost(SyncRoute, async (
            OfflineSyncBatchRequest request,
            ICurrentUser currentUser,
            IEntitlementChecker entitlements,
            OfflineSyncHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var hasAll = (await entitlements.CheckAsync(userId, EntitlementKeys.CoursesAllLevels, ct)).IsAllowed;
            var outcome = await handler.SyncActionsAsync(userId, hasAll, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .RequireEntitlement(EntitlementKeys.MobileOffline)
        .WithTags(ApiTags.Catalog);

        return app;
    }
}
