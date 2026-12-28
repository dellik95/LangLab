using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Features.Curriculum.Cms;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class AdminMediaEndpoints : IEndpoint
{
    public const string AdminMediaRoute = "/api/admin/media";
    public const string AdminMediaByIdRoute = "/api/admin/media/{id:guid}";
    public const string PublicMediaRoute = "/api/media/{id:guid}";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapAdminMediaEndpoints(app);

    private static IEndpointRouteBuilder MapAdminMediaEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(AdminMediaRoute, async (
            string? search,
            string? kind,
            string? language,
            int? page,
            int? pageSize,
            SearchMediaQueryHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(search, kind, language, page ?? 1, pageSize ?? 24, ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminMediaAssets")
        .WithTags(ApiTags.AdminMedia)
        .Produces<MediaAssetsPageDto>(StatusCodes.Status200OK);

        app.MapPost(AdminMediaRoute, async (
            HttpRequest request,
            ICurrentUser currentUser,
            UploadMediaCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var (upload, error) = await MultipartUpload.ReadAsync(request, isMedia: true, maxFileSizeBytes: MagicByteMediaScanner.MaxFileSizeBytes, ct);
            if (upload is null) return ApiOutcomeMapper.InvalidRequest(httpContext, error);
            var file = upload.File;
            var form = upload.Fields;

            using var ms = new MemoryStream((int)file.Length);
            await file.CopyToAsync(ms, ct);

            var outcome = await handler.HandleAsync(
                ms.ToArray(),
                file.FileName,
                file.ContentType,
                form["altText"].FirstOrDefault(),
                form["language"].FirstOrDefault(),
                form["transcriptText"].FirstOrDefault(),
                form["subtitlesVtt"].FirstOrDefault(),
                userId,
                ct);

            return outcome.ToHttpResult(httpContext, created => Results.Created(created.PublicUrl, created));
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .DisableAntiforgery()
        .WithName("UploadAdminMediaAsset")
        .WithTags(ApiTags.AdminMedia)
        .Produces<MediaAssetDto>(StatusCodes.Status201Created);

        app.MapPatch(AdminMediaByIdRoute, async (
            Guid id,
            UpdateMediaMetadataRequest request,
            UpdateMediaMetadataCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("UpdateAdminMediaMetadata")
        .WithTags(ApiTags.AdminMedia);

        app.MapDelete(AdminMediaByIdRoute, async (
            Guid id,
            DeleteMediaCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("DeleteAdminMediaAsset")
        .WithTags(ApiTags.AdminMedia);

        app.MapGet(PublicMediaRoute, async (
            Guid id,
            OpenMediaStreamQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(id, ct);
            return outcome.ToHttpResult(httpContext, payload =>
            {
                httpContext.Response.Headers.CacheControl = "public, max-age=86400";
                return Results.File(payload.Content, payload.Asset.MimeType, enableRangeProcessing: true);
            });
        })
        .AllowAnonymous()
        .WithName("GetMediaAssetBinary")
        .WithTags(ApiTags.AdminMedia);

        return app;
    }
}

