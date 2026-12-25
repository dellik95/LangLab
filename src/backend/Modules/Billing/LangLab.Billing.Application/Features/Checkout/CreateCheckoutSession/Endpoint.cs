using System.Security.Claims;
using LangLab.Billing.Application.Common;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Configuration;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Application.Features.Checkout.CreateCheckoutSession;

public sealed class CreateCheckoutSessionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(BillingRoutes.CheckoutRoute, async (
            CreateCheckoutRequest request,
            [FromHeader(Name = ApiHeaders.IdempotencyKey)] string idempotencyKey,
            ICurrentUser currentUser,
            ClaimsPrincipal principal,
            CreateCheckoutSessionCommandHandler handler,
            IOptions<PublicAppOptions> publicApp,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var email = principal.FindFirstValue(ClaimTypes.Email) ?? "learner@langlab.local";
            var name = principal.FindFirstValue(ClaimTypes.Name) ?? email;
            var baseUrl = publicApp.Value.BaseUrl.TrimEnd('/');
            var maskedIp = IpAddressMask.Mask(httpContext.Connection.RemoteIpAddress?.ToString());

            httpContext.Response.Headers.CacheControl = "no-store";
            var outcome = await handler.HandleAsync(userId, email, name, request, maskedIp, baseUrl, idempotencyKey, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .Produces<CheckoutSessionResponseDto>()
        .WithName("CreateBillingCheckoutSession")
        .WithTags(ApiTags.Billing);
    }
}
