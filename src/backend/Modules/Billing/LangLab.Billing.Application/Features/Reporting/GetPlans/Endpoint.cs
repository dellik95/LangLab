using LangLab.Billing.Application.Common;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Billing.Application.Features.Reporting.GetPlans;

public sealed class GetPlansEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(BillingRoutes.PlansRoute, async (GetPlansQueryHandler handler, CancellationToken ct) =>
        {
            var plans = await handler.HandleAsync(ct);
            return Results.Ok(plans);
        })
        .AllowAnonymous()
        .Produces<IReadOnlyList<BillingPlanDto>>()
        .WithName("GetBillingPlans")
        .WithTags(ApiTags.Billing);
    }
}
