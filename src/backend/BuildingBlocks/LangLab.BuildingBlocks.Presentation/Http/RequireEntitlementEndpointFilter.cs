using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Presentation.Constants;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace LangLab.BuildingBlocks.Presentation.Http;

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
        var problem = ApiOutcomeMapper.BuildProblemDetails(
            StatusCodes.Status403Forbidden,
            "https://langlab.eu/errors/entitlement-required",
            "Plan upgrade required",
            $"This feature requires the {result.RequiredPlan} plan.",
            EntitlementKeys.EntitlementRequiredErrorCode,
            traceId);
        problem.Instance = httpContext.Request.Path;
        problem.Extensions["requiredEntitlement"] = result.RequiredEntitlement;
        problem.Extensions["requiredPlan"] = result.RequiredPlan;
        problem.Extensions["currentPlan"] = result.CurrentPlanCode;

        return Results.Json(
            problem,
            contentType: ProblemDetailsConstants.ContentType,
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
