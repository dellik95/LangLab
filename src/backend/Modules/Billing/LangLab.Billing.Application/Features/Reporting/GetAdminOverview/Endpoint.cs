using LangLab.Billing.Application.Common;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Billing.Application.Features.Reporting.GetAdminOverview;

public sealed class GetAdminOverviewEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(BillingRoutes.AdminBillingOverviewRoute, async (
            GetAdminOverviewQueryHandler handler,
            CancellationToken ct) =>
        {
            var overview = await handler.HandleAsync(ct);
            return Results.Ok(overview);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminBillingOverview")
        .WithTags(ApiTags.Billing);
    }
}
