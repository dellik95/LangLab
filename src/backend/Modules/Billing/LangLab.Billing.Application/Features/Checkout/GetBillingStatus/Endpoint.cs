using LangLab.Billing.Application.Common;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Billing.Application.Features.Checkout.GetBillingStatus;

public sealed class GetBillingStatusEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(BillingRoutes.StatusRoute, async (GetBillingStatusQueryHandler handler) => Results.Ok(await handler.HandleAsync()))
            .AllowAnonymous()
            .Produces<BillingStatusDto>()
            .WithName("GetBillingStatus")
            .WithTags(ApiTags.Billing);
    }
}
