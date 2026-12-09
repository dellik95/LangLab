using LangLab.Billing.Application.Checkout;
using LangLab.Billing.Application.Webhooks;
using LangLab.Billing.Application.Subscriptions;
using LangLab.Billing.Application.Invoices;
using LangLab.Billing.Application.Reporting;
using System.Security.Claims;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Billing.Application;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class BillingEndpoints
{
    public const string PlansRoute = "/api/billing/plans";
    public const string StatusRoute = "/api/billing/status";
    public const string CheckoutRoute = "/api/billing/checkout";
    public const string CompleteDevCheckoutRoute = "/api/billing/checkout/dev-complete";
    public const string PortalRoute = "/api/billing/portal";
    public const string WebhooksRoute = "/api/billing/webhooks/{provider}";
    public const string MySubscriptionRoute = "/api/me/subscription";
    public const string MySubscriptionCancelRoute = "/api/me/subscription/cancel";
    public const string MySubscriptionResumeRoute = "/api/me/subscription/resume";
    public const string MyInvoicesRoute = "/api/me/invoices";
    public const string MyInvoicePdfRoute = "/api/me/invoices/{id:guid}/pdf";
    public const string AdminBillingOverviewRoute = "/api/admin/billing/overview";
    public const string AdminBillingRefundRoute = "/api/admin/billing/invoices/{id:guid}/refund";

    public static IEndpointRouteBuilder MapBillingEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(StatusRoute, async (GetBillingStatusQueryHandler handler) => Results.Ok(await handler.HandleAsync()))
        .AllowAnonymous()
        .WithName("GetBillingStatus")
        .WithTags(ApiTags.Billing);

        app.MapGet(PlansRoute, async (GetPlansQueryHandler handler, CancellationToken ct) =>
        {
            var plans = await handler.HandleAsync(ct);
            return Results.Ok(plans);
        })
        .AllowAnonymous()
        .WithName("GetBillingPlans")
        .WithTags(ApiTags.Billing);

        app.MapPost(CheckoutRoute, async (
            CreateCheckoutRequest request,
            ICurrentUser currentUser,
            ClaimsPrincipal principal,
            CreateCheckoutSessionCommandHandler handler,
            IConfiguration configuration,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var email = principal.FindFirstValue(ClaimTypes.Email) ?? "learner@langlab.local";
            var name = principal.FindFirstValue(ClaimTypes.Name) ?? email;
            var baseUrl = configuration["PublicApp:BaseUrl"] ?? "http://localhost:4200";
            var rawIp = httpContext.Connection.RemoteIpAddress?.ToString();
            var maskedIp = rawIp is not null && rawIp.Contains('.') ? string.Join('.', rawIp.Split('.').Take(3)) + ".0" : rawIp;

            var outcome = await handler.HandleAsync(userId, email, name, request, maskedIp, baseUrl, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("CreateBillingCheckoutSession")
        .WithTags(ApiTags.Billing);

        app.MapPost(CompleteDevCheckoutRoute, async (
            CompleteDevCheckoutRequest request,
            ICurrentUser currentUser,
            CompleteDevCheckoutCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(userId, request.SessionId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("CompleteDevBillingCheckout")
        .WithTags(ApiTags.Billing);

        app.MapPost(PortalRoute, async (
            ICurrentUser currentUser,
            CreatePortalSessionCommandHandler handler,
            IConfiguration configuration,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var baseUrl = configuration["PublicApp:BaseUrl"] ?? "http://localhost:4200";
            var portal = await handler.HandleAsync(userId, baseUrl, ct);
            return Results.Ok(portal);
        })
        .RequireAuthorization()
        .WithName("CreateBillingPortalSession")
        .WithTags(ApiTags.Billing);

        app.MapPost(WebhooksRoute, async (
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

        app.MapGet(MySubscriptionRoute, async (
            ICurrentUser currentUser,
            GetMySubscriptionQueryHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var sub = await handler.HandleAsync(userId, ct);
            return Results.Ok(sub);
        })
        .RequireAuthorization()
        .WithName("GetMySubscription")
        .WithTags(ApiTags.Billing);

        app.MapPost(MySubscriptionCancelRoute, async (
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

        app.MapPost(MySubscriptionResumeRoute, async (
            ICurrentUser currentUser,
            ResumeMySubscriptionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(userId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("ResumeMySubscription")
        .WithTags(ApiTags.Billing);

        app.MapGet(MyInvoicesRoute, async (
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

        app.MapGet(MyInvoicePdfRoute, async (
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

        app.MapGet(AdminBillingOverviewRoute, async (
            GetAdminOverviewQueryHandler handler,
            CancellationToken ct) =>
        {
            var overview = await handler.HandleAsync(ct);
            return Results.Ok(overview);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminBillingOverview")
        .WithTags(ApiTags.Billing);

        app.MapPost(AdminBillingRefundRoute, async (
            Guid id,
            AdminIssueRefundCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("AdminRefundInvoice")
        .WithTags(ApiTags.Billing);

        return app;
    }
}
