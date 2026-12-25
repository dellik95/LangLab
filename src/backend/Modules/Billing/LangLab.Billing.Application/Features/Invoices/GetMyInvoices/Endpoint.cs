using LangLab.Billing.Application.Common;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Billing.Application.Features.Invoices.GetMyInvoices;

public sealed class GetMyInvoicesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(BillingRoutes.MyInvoicesRoute, async (
            ICurrentUser currentUser,
            GetMyInvoicesQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var invoices = await handler.HandleAsync(userId, ct);
            return Results.Ok(invoices);
        })
        .RequireAuthorization()
        .WithName("GetMyInvoices")
        .WithTags(ApiTags.Billing);
    }
}
