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
            RemindersHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var dto = await handler.GetOrCreatePreferenceAsync(userId, ct);
            return Results.Ok(dto);
        })
        .RequireAuthorization()
        .WithName("GetMyReminderPreferences")
        .WithTags(ApiTags.Notifications);

        app.MapPut(MyRemindersRoute, async (
            UpdateReminderPreferenceRequest request,
            ICurrentUser currentUser,
            RemindersHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var dto = await handler.UpdatePreferenceAsync(userId, request, ct);
            return Results.Ok(dto);
        })
        .RequireAuthorization()
        .WithName("UpdateMyReminderPreferences")
        .WithTags(ApiTags.Notifications);

        app.MapPost(MyRemindersTestRoute, async (
            ICurrentUser currentUser,
            RemindersHandler handler,
            IConfiguration configuration,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var baseUrl = configuration["PublicApp:BaseUrl"] ?? "http://localhost:4200";
            var outcome = await handler.SendTestReminderAsync(userId, baseUrl, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("SendTestStudyReminder")
        .WithTags(ApiTags.Notifications);

        app.MapPost(MyPushSubscriptionsRoute, async (
            RegisterPushSubscriptionRequest request,
            ICurrentUser currentUser,
            RemindersHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var ua = httpContext.Request.Headers.UserAgent.ToString();
            var outcome = await handler.RegisterPushSubscriptionAsync(userId, request, ua, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization()
        .WithName("RegisterPushSubscription")
        .WithTags(ApiTags.Notifications);

        app.MapDelete(MyPushSubscriptionsRoute, async (
            string endpoint,
            ICurrentUser currentUser,
            RemindersHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var outcome = await handler.DeletePushSubscriptionAsync(userId, endpoint, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization()
        .WithName("DeletePushSubscription")
        .WithTags(ApiTags.Notifications);

        // RFC 8058 One-Click Unsubscribe (supports both POST from mail clients & GET from link click)
        app.MapPost(UnsubscribeRoute, async (
            string? token,
            RemindersHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.UnsubscribeByTokenAsync(token ?? string.Empty, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .AllowAnonymous()
        .WithName("OneClickUnsubscribePost")
        .WithTags(ApiTags.Notifications);

        app.MapGet(UnsubscribeRoute, async (
            string? token,
            RemindersHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.UnsubscribeByTokenAsync(token ?? string.Empty, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .AllowAnonymous()
        .WithName("OneClickUnsubscribeGet")
        .WithTags(ApiTags.Notifications);

        return app;
    }
}
