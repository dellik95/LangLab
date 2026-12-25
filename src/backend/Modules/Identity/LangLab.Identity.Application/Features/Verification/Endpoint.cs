using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Application.Common;
using LangLab.Identity.Application.Features.Register;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Identity.Application.Features.Verification;

public sealed class VerificationEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(IdentityRoutes.VerifyEmailRoute, async (
            VerifyEmailRequest request,
            VerifyEmailHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .WithName("VerifyEmail")
        .WithTags(ApiTags.Auth)
        .Produces<VerifyEmailResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPost(IdentityRoutes.ResendVerificationRoute, async (
            ResendVerificationRequest request,
            ResendVerificationHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, accepted => Results.Accepted(value: accepted));
        })
        .RequireRateLimiting(RateLimitPolicies.PublicAuth)
        .WithName("ResendVerification")
        .WithTags(ApiTags.Auth)
        .Produces<RegisterAcceptedResponse>(StatusCodes.Status202Accepted)
        .ProducesProblem(StatusCodes.Status400BadRequest);
    }
}
