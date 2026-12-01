using System.Diagnostics;
using FluentValidation;
using LangLab.Api.Constants;
using LangLab.Api.Http;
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

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(
                exception,
                "Unhandled exception on {Method} {Path} status={StatusCode} traceId={TraceId}",
                httpContext.Request.Method,
                httpContext.Request.Path.Value,
                statusCode,
                traceId);
        }
        else
        {
            logger.LogWarning(
                "Request failed on {Method} {Path} status={StatusCode} code={Code} traceId={TraceId}",
                httpContext.Request.Method,
                httpContext.Request.Path.Value,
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
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}

public sealed class RequestTraceLoggingMiddleware(
    RequestDelegate next,
    ILogger<RequestTraceLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var traceId = ApiOutcomeMapper.ResolveTraceId(context);
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[ApiHeaders.TraceId] = traceId;
            return Task.CompletedTask;
        });

        var stopwatch = Stopwatch.StartNew();
        await next(context);
        stopwatch.Stop();

        logger.LogInformation(
            "HTTP {Method} {Route} responded {StatusCode} in {ElapsedMs:F1}ms traceId={TraceId}",
            context.Request.Method,
            context.Request.Path.Value,
            context.Response.StatusCode,
            stopwatch.Elapsed.TotalMilliseconds,
            traceId);
    }
}
