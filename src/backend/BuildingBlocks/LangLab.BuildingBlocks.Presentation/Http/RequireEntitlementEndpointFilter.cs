using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.FeatureAccess;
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

        var pipeline = httpContext.RequestServices.GetService<IFeatureAccessPipeline>()
            ?? FeatureAccessPipeline.FromEntitlementChecker(
                httpContext.RequestServices.GetRequiredService<IEntitlementChecker>());

        var decision = await pipeline.EvaluateAsync(
            new FeatureAccessContext(userId, RequiredFeature: entitlementKey),
            httpContext.RequestAborted);
        if (decision.IsAllowed)
        {
            return await next(context);
        }

        var (statusCode, problem) = FeatureAccessProblemWriter.BuildProblem(httpContext, decision.Denial!);
        return Results.Json(
            problem,
            contentType: ProblemDetailsConstants.ContentType,
            statusCode: statusCode);
    }
}

public static class EntitlementEndpointBuilderExtensions
{
    public static RouteHandlerBuilder RequireEntitlement(
        this RouteHandlerBuilder builder,
        string entitlementKey) =>
        builder.RequireFeature(entitlementKey);
}
