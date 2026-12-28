using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Placement.Application.Features.Placement;
using LangLab.Identity.Contracts;

namespace LangLab.Placement.Application.Features.Placement;

public sealed class PlacementEndpoints : IEndpoint
{
    public const string StartPlacementRoute = "/api/me/placement";
    public const string LatestPlacementRoute = "/api/me/placement/latest";
    public const string SubmitPlacementAnswerRoute = "/api/me/placement/{id:guid}/answers";
    public const string FinishPlacementRoute = "/api/me/placement/{id:guid}/finish";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapPlacementEndpoints(app);

    private static IEndpointRouteBuilder MapPlacementEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPost(StartPlacementRoute, async (
            StartPlacementAttemptRequest? request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            StartOrResumePlacementAttemptCommandHandler handler,
            HttpContext http,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var req = request ?? new StartPlacementAttemptRequest();
            var ctx = await contextReader.GetAsync(userId, req.TargetLanguage, ct);
            req = req with
            {
                TargetLanguage = string.IsNullOrWhiteSpace(req.TargetLanguage) ? ctx.ActiveTargetLanguage : req.TargetLanguage,
                Goals = req.Goals is { Count: > 0 } ? req.Goals : ctx.Goals
            };

            var result = await handler.HandleAsync(userId, req, ct);
            return result.ToHttpResult(http, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("StartAdaptivePlacement")
        .WithTags(ApiTags.Placement)
        .Produces<PlacementAttemptDto>(StatusCodes.Status200OK);

        app.MapPost(SubmitPlacementAnswerRoute, async (
            Guid id,
            SubmitPlacementAnswerRequest request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            SubmitPlacementAnswerCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var ctx = await contextReader.GetAsync(userId, null, ct);
            var outcome = await handler.HandleAsync(userId, id, request, ct, ctx.Goals);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("SubmitAdaptivePlacementAnswer")
        .WithTags(ApiTags.Placement)
        .Produces<PlacementAttemptDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPost(FinishPlacementRoute, async (
            Guid id,
            FinishPlacementAttemptRequest? request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            FinishPlacementAttemptCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var ctx = await contextReader.GetAsync(userId, null, ct);
            var outcome = await handler.HandleAsync(userId, id, request, ct, ctx.Goals, ctx.Interests);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("FinishAdaptivePlacement")
        .WithTags(ApiTags.Placement)
        .Produces<PlacementAttemptDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(LatestPlacementRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            GetLatestPlacementAttemptQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var ctx = await contextReader.GetAsync(userId, language, ct);
            var latest = await handler.HandleAsync(userId, ctx.ActiveTargetLanguage, ct);
            return latest is null ? Results.NoContent() : Results.Ok(latest);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetLatestAdaptivePlacement")
        .WithTags(ApiTags.Placement)
        .Produces<PlacementAttemptDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status204NoContent);

        return app;
    }
}

