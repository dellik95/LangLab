using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Configuration;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Notifications.Application.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace LangLab.Notifications.Application.Features.Reminders;

public sealed class RemindersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(NotificationsRoutes.MyRemindersRoute, async (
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

        app.MapPut(NotificationsRoutes.MyRemindersRoute, async (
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

        app.MapPost(NotificationsRoutes.MyRemindersTestRoute, async (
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

        app.MapPost(NotificationsRoutes.MyPushSubscriptionsRoute, async (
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

        app.MapDelete(NotificationsRoutes.MyPushSubscriptionsRoute, async (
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

        app.MapPost(NotificationsRoutes.UnsubscribeRoute, async (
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

        app.MapGet(NotificationsRoutes.UnsubscribeRoute, async (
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
    }
}
