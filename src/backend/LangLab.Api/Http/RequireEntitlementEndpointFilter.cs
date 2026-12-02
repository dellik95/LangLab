using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using Microsoft.AspNetCore.Mvc;

namespace LangLab.Api.Http;

public sealed class RequireEntitlementEndpointFilter(string entitlementKey) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var httpContext = context.HttpContext;
        var currentUser = httpContext.RequestServices.GetRequiredService<ICurrentUser>();
        if (currentUser.UserId is not { } userId)
        {
            return Results.Unauthorized();
        }

        var checker = httpContext.RequestServices.GetRequiredService<IEntitlementChecker>();
        var result = await checker.CheckAsync(userId, entitlementKey, httpContext.RequestAborted);
        if (result.IsAllowed)
        {
            return await next(context);
        }

        var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Plan upgrade required",
            Detail = $"This feature requires the {result.RequiredPlan} plan.",
            Type = "https://langlab.eu/errors/entitlement-required",
            Instance = httpContext.Request.Path
        };
        problem.Extensions["code"] = EntitlementKeys.EntitlementRequiredErrorCode;
        problem.Extensions["requiredEntitlement"] = result.RequiredEntitlement;
        problem.Extensions["requiredPlan"] = result.RequiredPlan;
        problem.Extensions["currentPlan"] = result.CurrentPlanCode;
        problem.Extensions["traceId"] = traceId;

        return Results.Json(
            problem,
            contentType: "application/problem+json",
            statusCode: StatusCodes.Status403Forbidden);
    }
}

public static class EntitlementEndpointBuilderExtensions
{
    public static RouteHandlerBuilder RequireEntitlement(
        this RouteHandlerBuilder builder,
        string entitlementKey) =>
        builder
            .AddEndpointFilter(new RequireEntitlementEndpointFilter(entitlementKey))
            .ProducesProblem(StatusCodes.Status403Forbidden);
}
