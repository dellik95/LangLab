using LangLab.BuildingBlocks.Application.Configuration;
using LangLab.BuildingBlocks.Presentation.Constants;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LangLab.BuildingBlocks.Presentation.Http;

/// <summary>
/// Origin / Referer CSRF protection filter for cookie-authenticated endpoints.
/// </summary>
public sealed class OriginCsrfEndpointFilter(
    IOptions<PublicAppOptions> publicAppOptions,
    IHostEnvironment environment) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var req = context.HttpContext.Request;
        var originHeader = req.Headers.Origin.FirstOrDefault();
        var refererHeader = req.Headers.Referer.FirstOrDefault();

        var candidate = !string.IsNullOrWhiteSpace(originHeader) ? originHeader : refererHeader;
        if (!string.IsNullOrWhiteSpace(candidate))
        {
            if (!Uri.TryCreate(candidate, UriKind.Absolute, out var sourceUri) || !IsAllowedOrigin(sourceUri, req))
            {
                var traceId = ApiOutcomeMapper.ResolveTraceId(context.HttpContext);
                var problem = ApiOutcomeMapper.BuildProblemDetails(
                    StatusCodes.Status403Forbidden,
                    ProblemDetailsConstants.ForbiddenType,
                    ProblemDetailsConstants.ForbiddenTitle,
                    "Cross-origin cookie request rejected by CSRF origin check.",
                    "csrf.origin_mismatch",
                    traceId);
                return Results.Json(
                    problem,
                    contentType: ProblemDetailsConstants.ContentType,
                    statusCode: StatusCodes.Status403Forbidden);
            }
        }

        return await next(context);
    }

    private bool IsAllowedOrigin(Uri sourceUri, HttpRequest request)
    {
        var requestPort = request.Host.Port ?? (string.Equals(request.Scheme, "https", StringComparison.OrdinalIgnoreCase) ? 443 : 80);
        if (string.Equals(sourceUri.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(sourceUri.Host, request.Host.Host, StringComparison.OrdinalIgnoreCase) &&
            sourceUri.Port == requestPort)
        {
            return true;
        }

        var configuredBase = publicAppOptions.Value.BaseUrl;
        if (!string.IsNullOrWhiteSpace(configuredBase) &&
            Uri.TryCreate(configuredBase, UriKind.Absolute, out var allowedUri) &&
            string.Equals(sourceUri.Scheme, allowedUri.Scheme, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(sourceUri.Host, allowedUri.Host, StringComparison.OrdinalIgnoreCase) &&
            sourceUri.Port == allowedUri.Port)
        {
            return true;
        }

        if (environment.IsDevelopment() &&
            (sourceUri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
             sourceUri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return false;
    }
}
