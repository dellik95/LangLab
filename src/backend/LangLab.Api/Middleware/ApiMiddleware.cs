using System.Diagnostics;
using System.Diagnostics.Metrics;
using FluentValidation;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Observability;
using LangLab.BuildingBlocks.Domain.Constants;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Api.Middleware;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (httpContext.Response.HasStarted)
            return false;

        // A cancelled database command can surface as a provider exception.
        // Leave the 499 to request tracing without writing to a closed connection.
        if (httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
        httpContext.Response.Headers[ApiHeaders.TraceId] = traceId;

        var (statusCode, type, title, detail, code, fieldErrors) = exception switch
        {
            ValidationException validationException => (
                StatusCodes.Status400BadRequest,
                ProblemDetailsConstants.ValidationType,
                ProblemDetailsConstants.ValidationTitle,
                "One or more validation errors occurred.",
                ErrorCodes.ValidationFailed,
                (IReadOnlyDictionary<string, string[]>?)validationException.Errors
                    .GroupBy(e => string.IsNullOrEmpty(e.PropertyName)
                        ? e.PropertyName
                        : char.ToLowerInvariant(e.PropertyName[0]) + e.PropertyName[1..])
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray())),

            BadHttpRequestException => (
                StatusCodes.Status400BadRequest,
                ProblemDetailsConstants.ValidationType,
                ProblemDetailsConstants.ValidationTitle,
                "The request payload is malformed or invalid.",
                ErrorCodes.ValidationFailed,
                null),

            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                ProblemDetailsConstants.ConflictType,
                ProblemDetailsConstants.ConflictTitle,
                "The resource was modified by another request. Reload and retry.",
                ErrorCodes.Conflict,
                null),

            _ => (
                StatusCodes.Status500InternalServerError,
                ProblemDetailsConstants.ServerErrorType,
                ProblemDetailsConstants.ServerErrorTitle,
                "An unexpected error occurred.",
                ErrorCodes.UnexpectedFailure,
                null)
        };

        var safePath = PrivacyLogSanitizer.Sanitize(httpContext.Request.Path.Value);
        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(
                exception,
                "Unhandled exception on {Method} {Path} status={StatusCode} traceId={TraceId}",
                httpContext.Request.Method,
                safePath,
                statusCode,
                traceId);
        }
        else
        {
            logger.LogWarning(
                "Request failed on {Method} {Path} status={StatusCode} code={Code} traceId={TraceId}",
                httpContext.Request.Method,
                safePath,
                statusCode,
                code,
                traceId);
        }

        var problem = ApiOutcomeMapper.BuildProblemDetails(
            statusCode,
            type,
            title,
            detail,
            code,
            traceId,
            fieldErrors);

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = ProblemDetailsConstants.ContentType;
        await httpContext.Response.WriteAsJsonAsync(problem, options: null,
            contentType: ProblemDetailsConstants.ContentType, cancellationToken: cancellationToken);
        return true;
    }
}

public sealed class RequestTraceLoggingMiddleware(
    RequestDelegate next,
    ILogger<RequestTraceLoggingMiddleware> logger)
{
    private static readonly Meter HttpMeter = new("LangLab.Api.Http", "1.0.0");
    private static readonly Counter<long> RequestCounter = HttpMeter.CreateCounter<long>("langlab.http.requests");
    private static readonly Histogram<double> LatencyHistogram = HttpMeter.CreateHistogram<double>("langlab.http.duration_ms", "ms");

    public async Task InvokeAsync(HttpContext context)
    {
        var traceId = ApiOutcomeMapper.ResolveTraceId(context);
        Activity.Current?.SetTag("langlab.trace_id", traceId);
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[ApiHeaders.TraceId] = traceId;
            return Task.CompletedTask;
        });

        var stopwatch = Stopwatch.StartNew();
        await next(context);
        stopwatch.Stop();

        var statusCode = context.Response.StatusCode;
        var statusClass = $"{statusCode / 100}xx";
        var route = PrivacyLogSanitizer.Sanitize(context.Request.Path.Value);
        var tags = new TagList
        {
            { "method", context.Request.Method },
            { "status_class", statusClass },
            { "status_code", statusCode }
        };
        RequestCounter.Add(1, tags);
        LatencyHistogram.Record(stopwatch.Elapsed.TotalMilliseconds, tags);

        logger.LogInformation(
            "HTTP {Method} {Route} responded {StatusCode} in {ElapsedMs:F1}ms traceId={TraceId}",
            context.Request.Method,
            route,
            statusCode,
            stopwatch.Elapsed.TotalMilliseconds,
            traceId);
    }
}
