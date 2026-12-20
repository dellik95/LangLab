using LangLab.Api.Constants;
using LangLab.BuildingBlocks.Application.Configuration;
using Microsoft.Extensions.Options;

namespace LangLab.Api.Http;

/// <summary>
/// Origin / Referer CSRF protection filter for cookie-authenticated endpoints
/// (POST /api/auth/refresh and POST /api/auth/logout, #95 [SEC2]).
/// Rejects cross-origin browser requests while allowing same-origin and configured PublicApp BaseUrl.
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

        // Non-browser API/test clients that omit both Origin and Referer are permitted when no browser cookie hijack vector exists;
        // if EITHER Origin or Referer is present, it MUST match an allowed origin (scheme + host + port).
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
        // Same origin (scheme + host + effective port) as API request
        var requestPort = request.Host.Port ?? (string.Equals(request.Scheme, "https", StringComparison.OrdinalIgnoreCase) ? 443 : 80);
        if (string.Equals(sourceUri.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(sourceUri.Host, request.Host.Host, StringComparison.OrdinalIgnoreCase) &&
            sourceUri.Port == requestPort)
        {
            return true;
        }

        // Configured public frontend BaseUrl
        var configuredBase = publicAppOptions.Value.BaseUrl;
        if (!string.IsNullOrWhiteSpace(configuredBase) &&
            Uri.TryCreate(configuredBase, UriKind.Absolute, out var allowedUri) &&
            string.Equals(sourceUri.Scheme, allowedUri.Scheme, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(sourceUri.Host, allowedUri.Host, StringComparison.OrdinalIgnoreCase) &&
            sourceUri.Port == allowedUri.Port)
        {
            return true;
        }

        // Local development Angular / Vite ports
        if (environment.IsDevelopment() &&
            (sourceUri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
             sourceUri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return false;
    }
}
