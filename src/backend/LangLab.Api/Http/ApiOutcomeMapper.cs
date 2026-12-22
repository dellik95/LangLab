using System.Diagnostics;
using LangLab.Ai.Domain.Constants;
using LangLab.Api.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using Microsoft.AspNetCore.Mvc;

namespace LangLab.Api.Http;

public static class ApiOutcomeMapper
{
    public static string ResolveTraceId(HttpContext httpContext) =>
        Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;

    public static IResult InvalidRequest(HttpContext httpContext, string? detail) =>
        CreateProblem(StatusCodes.Status400BadRequest, ProblemDetailsConstants.ValidationType,
            ProblemDetailsConstants.ValidationTitle, detail ?? "Invalid request.",
            LangLab.BuildingBlocks.Domain.Constants.ErrorCodes.ValidationFailed, ResolveTraceId(httpContext));

    public static IResult ToProblemResult(this DomainFailure failure, HttpContext httpContext)
    {
        var traceId = ResolveTraceId(httpContext);

        return failure switch
        {
            ValidationFailure vf => CreateProblem(
                StatusCodes.Status400BadRequest,
                ProblemDetailsConstants.ValidationType,
                ProblemDetailsConstants.ValidationTitle,
                vf.Message,
                vf.Code,
                traceId,
                vf.FieldErrors),

            UnauthorizedFailure uf => CreateProblem(
                StatusCodes.Status401Unauthorized,
                ProblemDetailsConstants.UnauthorizedType,
                ProblemDetailsConstants.UnauthorizedTitle,
                uf.Message,
                uf.Code,
                traceId),

            ForbiddenFailure ff => CreateProblem(
                StatusCodes.Status403Forbidden,
                ProblemDetailsConstants.ForbiddenType,
                ProblemDetailsConstants.ForbiddenTitle,
                ff.Message,
                ff.Code,
                traceId),

            NotFoundFailure nf => CreateProblem(
                StatusCodes.Status404NotFound,
                ProblemDetailsConstants.NotFoundType,
                ProblemDetailsConstants.NotFoundTitle,
                nf.Message,
                nf.Code,
                traceId),

            ConflictFailure cf => CreateProblem(
                StatusCodes.Status409Conflict,
                ProblemDetailsConstants.ConflictType,
                ProblemDetailsConstants.ConflictTitle,
                cf.Message,
                cf.Code,
                traceId),

            TooManyRequestsFailure rf => CreateRateLimitedProblem(httpContext, rf, traceId),

            UnexpectedFailure { Code: AiErrorCodes.SchemaValidationFailed or AiErrorCodes.OutputTruncated } invalid =>
                CreateProblem(StatusCodes.Status502BadGateway, ProblemDetailsConstants.BadGatewayType,
                    ProblemDetailsConstants.BadGatewayTitle, invalid.Message, invalid.Code, traceId),

            UnexpectedFailure { Code: AiErrorCodes.ProviderUnavailable or AiErrorCodes.TranslationUnavailable
                or AiErrorCodes.TranslationProviderUnavailable or AiErrorCodes.SpeechUnavailable } unavailable =>
                CreateProblem(StatusCodes.Status503ServiceUnavailable, ProblemDetailsConstants.UnavailableType,
                    ProblemDetailsConstants.UnavailableTitle, unavailable.Message, unavailable.Code, traceId),

            UnexpectedFailure { Code: AiErrorCodes.ProviderTimeout } timeout =>
                CreateProblem(StatusCodes.Status504GatewayTimeout, ProblemDetailsConstants.GatewayTimeoutType,
                    ProblemDetailsConstants.GatewayTimeoutTitle, timeout.Message, timeout.Code, traceId),

            UnexpectedFailure xf => CreateProblem(
                StatusCodes.Status500InternalServerError,
                ProblemDetailsConstants.ServerErrorType,
                ProblemDetailsConstants.ServerErrorTitle,
                xf.Message,
                xf.Code,
                traceId)
        };
    }

    public static IResult ToHttpResult<TValue>(
        this Outcome<TValue> outcome,
        HttpContext httpContext,
        Func<TValue, IResult> onSuccess)
        where TValue : notnull => outcome switch
    {
        TValue value => onSuccess(value),
        DomainFailure failure => failure.ToProblemResult(httpContext)
    };

    public static IResult ToHttpResult(
        this CommandOutcome outcome,
        HttpContext httpContext,
        Func<IResult> onSuccess) => outcome switch
    {
        Success => onSuccess(),
        DomainFailure failure => failure.ToProblemResult(httpContext)
    };

    private static IResult CreateRateLimitedProblem(
        HttpContext httpContext,
        TooManyRequestsFailure failure,
        string traceId)
    {
        httpContext.Response.Headers[ApiHeaders.RetryAfter] = failure.RetryAfterSeconds.ToString();
        return CreateProblem(
            StatusCodes.Status429TooManyRequests,
            ProblemDetailsConstants.RateLimitedType,
            ProblemDetailsConstants.RateLimitedTitle,
            failure.Message,
            failure.Code,
            traceId);
    }

    public static ProblemDetails BuildProblemDetails(
        int statusCode,
        string type,
        string title,
        string detail,
        string code,
        string traceId,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Type = type,
            Title = title,
            Detail = detail
        };

        problem.Extensions[ProblemDetailsConstants.TraceIdExtension] = traceId;
        problem.Extensions[ProblemDetailsConstants.CodeExtension] = code;

        if (fieldErrors is { Count: > 0 })
        {
            problem.Extensions[ProblemDetailsConstants.ErrorsExtension] = fieldErrors;
        }

        return problem;
    }

    private static IResult CreateProblem(
        int statusCode,
        string type,
        string title,
        string detail,
        string code,
        string traceId,
        IReadOnlyDictionary<string, string[]>? fieldErrors = null)
    {
        var problem = BuildProblemDetails(statusCode, type, title, detail, code, traceId, fieldErrors);
        return Results.Json(problem, contentType: ProblemDetailsConstants.ContentType, statusCode: statusCode);
    }
}
