using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using Microsoft.AspNetCore.Http;

namespace LangLab.BuildingBlocks.Presentation.Http;

/// <summary>
/// Enforces declarative <see cref="RequiresFeatureAttribute"/> and <see cref="RequiresQuotaAttribute"/>
/// metadata on Minimal API endpoints through the unified <see cref="IFeatureAccessPipeline"/>.
/// </summary>
public sealed class FeatureAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext httpContext,
        ICurrentUser currentUser,
        IFeatureAccessPipeline pipeline)
    {
        var endpoint = httpContext.GetEndpoint();
        if (endpoint is null)
        {
            await next(httpContext);
            return;
        }

        var requiredFeatures = endpoint.Metadata.GetOrderedMetadata<RequiresFeatureAttribute>();
        var requiredQuotas = endpoint.Metadata.GetOrderedMetadata<RequiresQuotaAttribute>();
        if (requiredFeatures.Count == 0 && requiredQuotas.Count == 0)
        {
            await next(httpContext);
            return;
        }

        if (currentUser.UserId is not { } userId)
        {
            httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var cancellationToken = httpContext.RequestAborted;

        foreach (var feature in requiredFeatures)
        {
            var decision = await pipeline.EvaluateAsync(
                new FeatureAccessContext(userId, RequiredFeature: feature.FeatureKey),
                cancellationToken);
            if (!decision.IsAllowed && decision.Denial is not null)
            {
                await FeatureAccessProblemWriter.WriteDenialAsync(httpContext, decision.Denial);
                return;
            }
        }

        foreach (var quota in requiredQuotas)
        {
            var decision = await pipeline.EvaluateAsync(
                new FeatureAccessContext(
                    userId,
                    QuotaResource: quota.ResourceKey,
                    QuotaScope: quota.Scope,
                    EstimatedUnits: quota.EstimatedUnits),
                cancellationToken);
            if (!decision.IsAllowed && decision.Denial is not null)
            {
                await FeatureAccessProblemWriter.WriteDenialAsync(httpContext, decision.Denial);
                return;
            }
        }

        await next(httpContext);
    }
}
