using System.Text;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Identity.Application.Privacy;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Enums;

namespace LangLab.Api.Endpoints;

public static class PrivacyEndpoints
{
    public const string DataRequestsRoute = "/api/me/data-requests";
    public const string DataRequestByIdRoute = "/api/me/data-requests/{id:guid}";
    public const string DataRequestDownloadRoute = "/api/me/data-requests/{id:guid}/download";

    public static IEndpointRouteBuilder MapPrivacyEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(DataRequestsRoute, async (
            ICurrentUser currentUser,
            PrivacyDataRequestService service,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var list = await service.ListOwnAsync(userId, ct);
            return Results.Ok(list);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("ListMyDataRequests")
        .WithTags(ApiTags.Profile)
        .Produces<IReadOnlyList<DataRequestDto>>(StatusCodes.Status200OK);

        app.MapPost(DataRequestsRoute, async (
            CreateDataRequestInput input,
            ICurrentUser currentUser,
            PrivacyDataRequestService service,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var (result, error, kind) = await service.CreateAsync(userId, input, traceId, ct);
            var statusCode = ToStatusCode(kind);
            if (result is null)
            {
                var problem = ApiOutcomeMapper.BuildProblemDetails(
                    statusCode,
                    ProblemDetailsConstants.ValidationType,
                    "Privacy request failed",
                    error ?? "Unable to process data request.",
                    "privacy.data_request_failed",
                    traceId);
                return Results.Json(problem, contentType: ProblemDetailsConstants.ContentType, statusCode: statusCode);
            }

            if (input.Type == DataRequestType.Delete)
            {
                AuthEndpoints.ClearRefreshCookie(httpContext);
            }

            if (kind == PrivacyResultKind.Accepted) return Results.Accepted($"{DataRequestsRoute}/{result.Id}", result);
            return statusCode == StatusCodes.Status201Created
                ? Results.Created($"{DataRequestsRoute}/{result.Id}", result)
                : Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("CreateMyDataRequest")
        .WithTags(ApiTags.Profile)
        .Produces<DataRequestDto>(StatusCodes.Status202Accepted)
        .Produces<DataRequestDto>(StatusCodes.Status201Created)
        .Produces<DataRequestDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapGet(DataRequestByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            PrivacyDataRequestService service,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var dto = await service.GetOwnByIdAsync(userId, id, ct);
            if (dto is null)
            {
                var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
                var problem = ApiOutcomeMapper.BuildProblemDetails(
                    StatusCodes.Status404NotFound,
                    ProblemDetailsConstants.NotFoundType,
                    ProblemDetailsConstants.NotFoundTitle,
                    "Data request not found.",
                    "privacy.data_request_not_found",
                    traceId);
                return Results.Json(problem, contentType: ProblemDetailsConstants.ContentType, statusCode: StatusCodes.Status404NotFound);
            }

            return Results.Ok(dto);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyDataRequest")
        .WithTags(ApiTags.Profile)
        .Produces<DataRequestDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(DataRequestDownloadRoute, async (
            Guid id,
            string? token,
            ICurrentUser currentUser,
            PrivacyDataRequestService service,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var download = await service.DownloadExportAsync(userId, id, token, ct);
            if (ToStatusCode(download.Kind) != StatusCodes.Status200OK || download.PayloadJson is null)
            {
                var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
                var problem = ApiOutcomeMapper.BuildProblemDetails(
                    ToStatusCode(download.Kind),
                    ProblemDetailsConstants.NotFoundType,
                    "Export unavailable",
                    download.ErrorMessage ?? "Export archive is no longer available.",
                    "privacy.export_unavailable",
                    traceId);
                return Results.Json(problem, contentType: ProblemDetailsConstants.ContentType, statusCode: ToStatusCode(download.Kind));
            }

            var bytes = Encoding.UTF8.GetBytes(download.PayloadJson);
            return Results.File(bytes, "application/json", download.FileName);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("DownloadMyDataExport")
        .WithTags(ApiTags.Profile)
        .Produces(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status410Gone);

        return app;
    }
    private static int ToStatusCode(PrivacyResultKind kind) => kind switch
    {
        PrivacyResultKind.Completed => StatusCodes.Status200OK,
        PrivacyResultKind.Accepted => StatusCodes.Status202Accepted,
        PrivacyResultKind.Created => StatusCodes.Status201Created,
        PrivacyResultKind.Missing => StatusCodes.Status404NotFound,
        PrivacyResultKind.Invalid => StatusCodes.Status400BadRequest,
        PrivacyResultKind.Expired => StatusCodes.Status410Gone,
        PrivacyResultKind.Forbidden => StatusCodes.Status403Forbidden,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
