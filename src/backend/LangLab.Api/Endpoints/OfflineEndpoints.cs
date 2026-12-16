using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts.Authorization;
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
            IUserSessionAccessor userSession,
            GetCourseManifestQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (userSession.Current.UserId is not { } userId) return Results.Unauthorized();
            var hasAll = userSession.Current.HasFeature(EntitlementKeys.CoursesAllLevels);
            var outcome = await handler.HandleAsync(userId, courseId, hasAll, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .RequireEntitlement(EntitlementKeys.MobileOffline)
        .Produces<OfflineCourseManifestDto>()
        .WithTags(ApiTags.Catalog);

        app.MapPost(SyncRoute, async (
            OfflineSyncBatchRequest request,
            IUserSessionAccessor userSession,
            SyncActionsCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (userSession.Current.UserId is not { } userId) return Results.Unauthorized();
            var hasAll = userSession.Current.HasFeature(EntitlementKeys.CoursesAllLevels);
            var outcome = await handler.HandleAsync(userId, hasAll, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .RequireEntitlement(EntitlementKeys.MobileOffline)
        .Produces<OfflineSyncBatchResponse>()
        .WithTags(ApiTags.Catalog);

        return app;
    }
}
