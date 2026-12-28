using LangLab.Billing.Application.Common;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Billing.Application.Features.Subscriptions.CancelMySubscription;

public sealed class CancelMySubscriptionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(BillingRoutes.MySubscriptionCancelRoute, async (
            ICurrentUser currentUser,
            CancelMySubscriptionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(userId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("CancelMySubscription")
        .WithTags(ApiTags.Billing);
    }
}
