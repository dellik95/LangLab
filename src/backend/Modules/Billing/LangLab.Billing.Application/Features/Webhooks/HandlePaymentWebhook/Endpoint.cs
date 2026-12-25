using LangLab.Billing.Application.Common;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Billing.Application.Features.Webhooks.HandlePaymentWebhook;

public sealed class HandlePaymentWebhookEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(BillingRoutes.WebhooksRoute, async (
            string provider,
            HttpRequest request,
            PaymentWebhookHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            using var reader = new StreamReader(request.Body);
            var rawPayload = await reader.ReadToEndAsync(ct);
            var sig = request.Headers["Stripe-Signature"].FirstOrDefault();

            var outcome = await handler.HandleAsync(provider, rawPayload, sig, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .AllowAnonymous()
        .WithName("HandleBillingWebhook")
        .WithTags(ApiTags.Billing);
    }
}
