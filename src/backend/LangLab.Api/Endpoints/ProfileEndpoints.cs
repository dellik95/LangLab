using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.Profile;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class ProfileEndpoints
{
    public const string MeProfileRoute = "/api/me/profile";
    public const string MeLocaleRoute = "/api/me/locale";

    public static IEndpointRouteBuilder MapProfileEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(MeProfileRoute, async (
            string? targetLanguage,
            ICurrentUser currentUser,
            GetOrCreateProfileCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, targetLanguage, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyProfile")
        .WithTags(ApiTags.Profile)
        .Produces<UserProfileDto>(StatusCodes.Status200OK);

        app.MapPatch(MeProfileRoute, async (
            PatchUserProfileRequest request,
            ICurrentUser currentUser,
            UpdateProfileCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("PatchMyProfile")
        .WithTags(ApiTags.Profile)
        .Produces<UserProfileDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapPut(MeLocaleRoute, async (
            UpdateUiLocaleRequest request,
            ICurrentUser currentUser,
            UpdateUiLocaleCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(userId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("UpdateMyUiLocale")
        .WithTags(ApiTags.Profile)
        .Produces<UpdateUiLocaleResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }
}
