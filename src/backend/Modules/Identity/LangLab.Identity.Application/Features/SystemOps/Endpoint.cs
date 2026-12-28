using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Application.Common;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Identity.Application.Features.SystemOps;

public sealed class SystemOpsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(IdentityRoutes.JobsRoute, async (int? limit, ListSystemJobsCommandHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(limit ?? 30, ct)))
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapPost(IdentityRoutes.RetryJobRoute, async (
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

        app.MapGet(IdentityRoutes.SettingsRoute, async (ListSettingsCommandHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapPatch(IdentityRoutes.SettingByKeyRoute, async (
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

        app.MapGet(IdentityRoutes.FeatureFlagsRoute, async (ListFeatureFlagsCommandHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.SupportRead)
        .WithTags(ApiTags.AdminAnalytics);

        app.MapPatch(IdentityRoutes.FeatureFlagByKeyRoute, async (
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

        app.MapGet(IdentityRoutes.AuditRoute, async (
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
    }
}
