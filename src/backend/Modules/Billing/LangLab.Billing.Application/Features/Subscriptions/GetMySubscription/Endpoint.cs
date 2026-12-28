using LangLab.Billing.Application.Common;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Billing.Application.Features.Subscriptions.GetMySubscription;

public sealed class GetMySubscriptionEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(BillingRoutes.MySubscriptionRoute, async (
            ICurrentUser currentUser,
            GetMySubscriptionQueryHandler handler,
            string? checkoutSessionId,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var sub = await handler.HandleAsync(userId, ct, checkoutSessionId);
            return Results.Ok(sub);
        })
        .RequireAuthorization()
        .WithName("GetMySubscription")
        .WithTags(ApiTags.Billing);
    }
}
