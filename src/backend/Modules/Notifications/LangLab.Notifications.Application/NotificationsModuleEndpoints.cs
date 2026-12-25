using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Notifications.Application;

public static class NotificationsModuleEndpoints
{
    public static IEndpointRouteBuilder MapNotificationsModule(this IEndpointRouteBuilder app)
    {
        app.MapModuleEndpoints(typeof(NotificationsModuleEndpoints).Assembly);
        return app;
    }
}
