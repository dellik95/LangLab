using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Application.Common;
using LangLab.Identity.Application.Features.Register;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Identity.Application.Features.PasswordRecovery;

public sealed class PasswordRecoveryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(IdentityRoutes.ForgotPasswordRoute, async (
            ForgotPasswordRequest request,
            ForgotPasswordHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, accepted => Results.Accepted(value: accepted));
        })
        .RequireRateLimiting(RateLimitPolicies.PublicAuth)
        .WithName("ForgotPassword")
        .WithTags(ApiTags.Auth)
        .Produces<RegisterAcceptedResponse>(StatusCodes.Status202Accepted)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPost(IdentityRoutes.ResetPasswordRoute, async (
            ResetPasswordRequest request,
            ResetPasswordHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(request, traceId, ct);
            return outcome.ToHttpResult(httpContext, response =>
            {
                AuthCookies.ClearRefreshCookie(httpContext);
                return Results.Ok(response);
            });
        })
        .RequireRateLimiting(RateLimitPolicies.PublicAuth)
        .WithName("ResetPassword")
        .WithTags(ApiTags.Auth)
        .Produces<ResetPasswordResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);
    }
}
