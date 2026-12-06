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
        app.MapGet(StatusRoute, (BillingHandler handler) => Results.Ok(handler.GetBillingStatus()))
        .AllowAnonymous()
        .WithName("GetBillingStatus")
        .WithTags(ApiTags.Billing);

        app.MapGet(PlansRoute, async (BillingHandler handler, CancellationToken ct) =>
        {
            var plans = await handler.GetPlansAsync(ct);
            return Results.Ok(plans);
        })
        .AllowAnonymous()
        .WithName("GetBillingPlans")
        .WithTags(ApiTags.Billing);

        app.MapPost(CheckoutRoute, async (
            CreateCheckoutRequest request,
            ICurrentUser currentUser,
            ClaimsPrincipal principal,
            BillingHandler handler,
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

            var outcome = await handler.CreateCheckoutSessionAsync(userId, email, name, request, maskedIp, baseUrl, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("CreateBillingCheckoutSession")
        .WithTags(ApiTags.Billing);

        app.MapPost(CompleteDevCheckoutRoute, async (
            CompleteDevCheckoutRequest request,
            ICurrentUser currentUser,
            BillingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.CompleteDevCheckoutAsync(userId, request.SessionId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("CompleteDevBillingCheckout")
        .WithTags(ApiTags.Billing);

        app.MapPost(PortalRoute, async (
            ICurrentUser currentUser,
            BillingHandler handler,
            IConfiguration configuration,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var baseUrl = configuration["PublicApp:BaseUrl"] ?? "http://localhost:4200";
            var portal = await handler.CreatePortalSessionAsync(userId, baseUrl, ct);
            return Results.Ok(portal);
        })
        .RequireAuthorization()
        .WithName("CreateBillingPortalSession")
        .WithTags(ApiTags.Billing);

        app.MapPost(WebhooksRoute, async (
            string provider,
            HttpRequest request,
            BillingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            using var reader = new StreamReader(request.Body);
            var rawPayload = await reader.ReadToEndAsync(ct);
            var sig = request.Headers["Stripe-Signature"].FirstOrDefault();

            var outcome = await handler.HandleWebhookAsync(provider, rawPayload, sig, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .AllowAnonymous()
        .WithName("HandleBillingWebhook")
        .WithTags(ApiTags.Billing);

        app.MapGet(MySubscriptionRoute, async (
            ICurrentUser currentUser,
            BillingHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var sub = await handler.GetMySubscriptionAsync(userId, ct);
            return Results.Ok(sub);
        })
        .RequireAuthorization()
        .WithName("GetMySubscription")
        .WithTags(ApiTags.Billing);

        app.MapPost(MySubscriptionCancelRoute, async (
            ICurrentUser currentUser,
            BillingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.CancelMySubscriptionAsync(userId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("CancelMySubscription")
        .WithTags(ApiTags.Billing);

        app.MapPost(MySubscriptionResumeRoute, async (
            ICurrentUser currentUser,
            BillingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.ResumeMySubscriptionAsync(userId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("ResumeMySubscription")
        .WithTags(ApiTags.Billing);

        app.MapGet(MyInvoicesRoute, async (
            ICurrentUser currentUser,
            BillingHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var invoices = await handler.GetMyInvoicesAsync(userId, ct);
            return Results.Ok(invoices);
        })
        .RequireAuthorization()
        .WithName("GetMyInvoices")
        .WithTags(ApiTags.Billing);

        app.MapGet(MyInvoicePdfRoute, async (
            Guid id,
            ICurrentUser currentUser,
            ClaimsPrincipal principal,
            BillingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var isAdmin = principal.IsInRole(IdentityRoles.Administrator);
            var outcome = await handler.DownloadInvoicePdfAsync(userId, id, isAdmin, ct);
            return outcome.ToHttpResult(httpContext, file =>
                Results.File(file.PdfBytes, "application/pdf", file.FileName));
        })
        .RequireAuthorization()
        .WithName("DownloadMyInvoicePdf")
        .WithTags(ApiTags.Billing);

        app.MapGet(AdminBillingOverviewRoute, async (
            BillingHandler handler,
            CancellationToken ct) =>
        {
            var overview = await handler.GetAdminOverviewAsync(ct);
            return Results.Ok(overview);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminBillingOverview")
        .WithTags(ApiTags.Billing);

        app.MapPost(AdminBillingRefundRoute, async (
            Guid id,
            BillingHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.AdminIssueRefundAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("AdminRefundInvoice")
        .WithTags(ApiTags.Billing);

        return app;
    }
}
