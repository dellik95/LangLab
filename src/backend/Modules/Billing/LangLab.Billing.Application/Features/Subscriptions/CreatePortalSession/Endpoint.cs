using LangLab.Billing.Application.Common;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Configuration;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace LangLab.Billing.Application.Features.Subscriptions.CreatePortalSession;

public sealed class CreatePortalSessionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(BillingRoutes.PortalRoute, async (
            ICurrentUser currentUser,
            CreatePortalSessionCommandHandler handler,
            HttpContext httpContext,
            IOptions<PublicAppOptions> publicApp,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var baseUrl = publicApp.Value.BaseUrl.TrimEnd('/');
            var portal = await handler.HandleAsync(userId, baseUrl, ct);
            return portal.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("CreateBillingPortalSession")
        .WithTags(ApiTags.Billing);
    }
}
