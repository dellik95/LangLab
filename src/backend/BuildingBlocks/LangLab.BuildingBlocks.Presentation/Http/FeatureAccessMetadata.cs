using System.Globalization;
using LangLab.BuildingBlocks.Application.FeatureAccess;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Presentation.Constants;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LangLab.BuildingBlocks.Presentation.Http;

/// <summary>
/// Declarative endpoint/class metadata requiring a subscription feature entitlement.
/// Enforced centrally by <see cref="FeatureAccessMiddleware"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequiresFeatureAttribute(string featureKey) : Attribute
{
    public string FeatureKey { get; } = featureKey;
}

/// <summary>
/// Declarative endpoint/class metadata requiring remaining metered quota (e.g. AI tokens or cloud translation chars).
/// Enforced centrally by <see cref="FeatureAccessMiddleware"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequiresQuotaAttribute(
    string resourceKey,
    string? scope = null,
    long estimatedUnits = 1) : Attribute
{
    public string ResourceKey { get; } = resourceKey;
    public string? Scope { get; } = scope;
    public long EstimatedUnits { get; } = estimatedUnits;
}

public static class FeatureAccessProblemWriter
{
    public static (int StatusCode, ProblemDetails Problem) BuildProblem(
        HttpContext httpContext,
        FeatureAccessDenial denial)
    {
        var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
        if (denial.Kind == FeatureAccessDenialKind.QuotaExceeded)
        {
            var problem = ApiOutcomeMapper.BuildProblemDetails(
                StatusCodes.Status429TooManyRequests,
                FeatureAccessProblemDetails.QuotaExceededType,
                FeatureAccessProblemDetails.QuotaExceededTitle,
                denial.Message,
                denial.ErrorCode,
                traceId);
            problem.Instance = httpContext.Request.Path;

            if (!string.IsNullOrWhiteSpace(denial.QuotaResource))
            {
                problem.Extensions[FeatureAccessProblemDetails.QuotaResourceExtension] = denial.QuotaResource;
            }

            if (!string.IsNullOrWhiteSpace(denial.QuotaScope))
            {
                problem.Extensions[FeatureAccessProblemDetails.QuotaScopeExtension] = denial.QuotaScope;
            }

            if (denial.QuotaLimit.HasValue)
            {
                problem.Extensions[FeatureAccessProblemDetails.QuotaLimitExtension] = denial.QuotaLimit.Value;
            }

            if (denial.QuotaUsed.HasValue)
            {
                problem.Extensions[FeatureAccessProblemDetails.QuotaUsedExtension] = denial.QuotaUsed.Value;
            }

            if (denial.QuotaRemaining.HasValue)
            {
                problem.Extensions[FeatureAccessProblemDetails.QuotaRemainingExtension] = denial.QuotaRemaining.Value;
            }

            if (denial.RetryAfterSeconds.HasValue)
            {
                problem.Extensions[FeatureAccessProblemDetails.RetryAfterSecondsExtension] = denial.RetryAfterSeconds.Value;
            }

            if (!string.IsNullOrWhiteSpace(denial.CurrentPlanCode))
            {
                problem.Extensions[FeatureAccessProblemDetails.CurrentPlanExtension] = denial.CurrentPlanCode;
            }

            return (StatusCodes.Status429TooManyRequests, problem);
        }

        var forbidden = ApiOutcomeMapper.BuildProblemDetails(
            StatusCodes.Status403Forbidden,
            FeatureAccessProblemDetails.EntitlementRequiredType,
            FeatureAccessProblemDetails.EntitlementRequiredTitle,
            denial.Message,
            denial.ErrorCode,
            traceId);
        forbidden.Instance = httpContext.Request.Path;

        if (!string.IsNullOrWhiteSpace(denial.RequiredFeature))
        {
            forbidden.Extensions[FeatureAccessProblemDetails.RequiredEntitlementExtension] = denial.RequiredFeature;
        }

        if (!string.IsNullOrWhiteSpace(denial.RequiredPlan))
        {
            forbidden.Extensions[FeatureAccessProblemDetails.RequiredPlanExtension] = denial.RequiredPlan;
        }

        if (!string.IsNullOrWhiteSpace(denial.CurrentPlanCode))
        {
            forbidden.Extensions[FeatureAccessProblemDetails.CurrentPlanExtension] = denial.CurrentPlanCode;
        }

        return (StatusCodes.Status403Forbidden, forbidden);
    }

    public static async Task WriteDenialAsync(HttpContext httpContext, FeatureAccessDenial denial)
    {
        var (statusCode, problem) = BuildProblem(httpContext, denial);
        if (denial.Kind == FeatureAccessDenialKind.QuotaExceeded && denial.RetryAfterSeconds is > 0)
        {
            httpContext.Response.Headers.RetryAfter =
                denial.RetryAfterSeconds.Value.ToString(CultureInfo.InvariantCulture);
        }

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = ProblemDetailsConstants.ContentType;
        await httpContext.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: ProblemDetailsConstants.ContentType,
            cancellationToken: httpContext.RequestAborted);
    }
}

public static class FeatureAccessEndpointExtensions
{
    public static RouteHandlerBuilder RequireFeature(
        this RouteHandlerBuilder builder,
        string featureKey) =>
        builder
            .WithMetadata(new RequiresFeatureAttribute(featureKey))
            .ProducesProblem(StatusCodes.Status403Forbidden);

    public static RouteHandlerBuilder RequireQuota(
        this RouteHandlerBuilder builder,
        string resourceKey,
        string? scope = null,
        long estimatedUnits = 1) =>
        builder
            .WithMetadata(new RequiresQuotaAttribute(resourceKey, scope, estimatedUnits))
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
}
