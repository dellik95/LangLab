using LangLab.BuildingBlocks.Application.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.BuildingBlocks.Presentation.Http;

public sealed class RequireAuthenticatedUserEndpointFilter : IEndpointFilter
{
    public const string UserIdItemKey = "LangLab.AuthenticatedUserId";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
        if (currentUser.UserId is not { } userId)
        {
            return Results.Unauthorized();
        }

        context.HttpContext.Items[UserIdItemKey] = userId;
        return await next(context);
    }
}

public static class AuthenticatedUserEndpointExtensions
{
    public static RouteHandlerBuilder RequireAuthenticatedUser(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<RequireAuthenticatedUserEndpointFilter>();

    public static RouteGroupBuilder RequireAuthenticatedUser(this RouteGroupBuilder group) =>
        group.AddEndpointFilter<RequireAuthenticatedUserEndpointFilter>();

    public static Guid GetRequiredUserId(this HttpContext httpContext)
    {
        if (httpContext.Items.TryGetValue(RequireAuthenticatedUserEndpointFilter.UserIdItemKey, out var value)
            && value is Guid cachedUserId)
        {
            return cachedUserId;
        }

        var currentUser = httpContext.RequestServices.GetRequiredService<ICurrentUser>();
        return currentUser.UserId
            ?? throw new UnauthorizedAccessException("Authenticated user identifier is not available on HttpContext.");
    }
}
