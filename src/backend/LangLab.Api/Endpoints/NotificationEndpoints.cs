using LangLab.BuildingBlocks.Application.Configuration;
using Microsoft.Extensions.Options;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Application.Reminders;

namespace LangLab.Api.Endpoints;

public static class NotificationEndpoints
{
    public const string MyRemindersRoute = "/api/me/reminders";
    public const string MyRemindersTestRoute = "/api/me/reminders/test";
    public const string MyPushSubscriptionsRoute = "/api/me/push-subscriptions";
    public const string UnsubscribeRoute = "/api/notifications/unsubscribe";

    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(MyRemindersRoute, async (
            ICurrentUser currentUser,
            GetOrCreatePreferenceCommandHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var dto = await handler.HandleAsync(userId, ct);
            return Results.Ok(dto);
        })
        .RequireAuthorization()
        .WithName("GetMyReminderPreferences")
        .WithTags(ApiTags.Notifications);

        app.MapPut(MyRemindersRoute, async (
            UpdateReminderPreferenceRequest request,
            ICurrentUser currentUser,
            UpdatePreferenceCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(userId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("UpdateMyReminderPreferences")
        .WithTags(ApiTags.Notifications);

        app.MapPost(MyRemindersTestRoute, async (
            ICurrentUser currentUser,
            SendTestReminderCommandHandler handler,
            IOptions<PublicAppOptions> publicApp,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var baseUrl = publicApp.Value.BaseUrl.TrimEnd('/');
            var outcome = await handler.HandleAsync(userId, baseUrl, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("SendTestStudyReminder")
        .WithTags(ApiTags.Notifications);

        app.MapPost(MyPushSubscriptionsRoute, async (
            RegisterPushSubscriptionRequest request,
            ICurrentUser currentUser,
            RegisterPushSubscriptionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var ua = httpContext.Request.Headers.UserAgent.ToString();
            var outcome = await handler.HandleAsync(userId, request, ua, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization()
        .WithName("RegisterPushSubscription")
        .WithTags(ApiTags.Notifications);

        app.MapDelete(MyPushSubscriptionsRoute, async (
            string endpoint,
            ICurrentUser currentUser,
            DeletePushSubscriptionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(userId, endpoint, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization()
        .WithName("DeletePushSubscription")
        .WithTags(ApiTags.Notifications);

        // RFC 8058 One-Click Unsubscribe (supports both POST from mail clients & GET from link click)
        app.MapPost(UnsubscribeRoute, async (
            string? token,
            UnsubscribeByTokenCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(token ?? string.Empty, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .AllowAnonymous()
        .WithName("OneClickUnsubscribePost")
        .WithTags(ApiTags.Notifications);

        app.MapGet(UnsubscribeRoute, async (
            string? token,
            UnsubscribeByTokenCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(token ?? string.Empty, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .AllowAnonymous()
        .WithName("OneClickUnsubscribeGet")
        .WithTags(ApiTags.Notifications);

        return app;
    }
}
