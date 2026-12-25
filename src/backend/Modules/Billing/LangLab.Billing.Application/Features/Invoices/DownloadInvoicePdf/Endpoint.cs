using System.Security.Claims;
using LangLab.Billing.Application.Common;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Billing.Application.Features.Invoices.DownloadInvoicePdf;

public sealed class DownloadInvoicePdfEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(BillingRoutes.MyInvoicePdfRoute, async (
            Guid id,
            ICurrentUser currentUser,
            ClaimsPrincipal principal,
            DownloadInvoicePdfQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var isAdmin = principal.IsInRole(IdentityRoles.Administrator);
            var outcome = await handler.HandleAsync(userId, id, isAdmin, ct);
            return outcome.ToHttpResult(httpContext, file =>
                Results.File(file.PdfBytes, "application/pdf", file.FileName));
        })
        .RequireAuthorization()
        .WithName("DownloadMyInvoicePdf")
        .WithTags(ApiTags.Billing);
    }
}
