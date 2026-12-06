using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Cms;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AdminMediaEndpoints
{
    public const string AdminMediaRoute = "/api/admin/media";
    public const string AdminMediaByIdRoute = "/api/admin/media/{id:guid}";
    public const string PublicMediaRoute = "/api/media/{id:guid}";

    public static IEndpointRouteBuilder MapAdminMediaEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(AdminMediaRoute, async (
            string? search,
            string? kind,
            string? language,
            int? page,
            int? pageSize,
            MediaLibraryHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.QueryAsync(search, kind, language, page ?? 1, pageSize ?? 24, ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminMediaAssets")
        .WithTags(ApiTags.AdminMedia)
        .Produces<MediaAssetsPageDto>(StatusCodes.Status200OK);

        app.MapPost(AdminMediaRoute, async (
            HttpRequest request,
            ICurrentUser currentUser,
            MediaLibraryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            if (!request.HasFormContentType)
            {
                return Results.BadRequest(new { detail = "Multipart form data with 'file' field is required." });
            }

            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file is null || file.Length == 0)
            {
                return Results.BadRequest(new { detail = "A non-empty file is required." });
            }

            if (file.Length > MagicByteMediaScanner.MaxFileSizeBytes)
            {
                return Results.BadRequest(new { detail = "File exceeds maximum 10 MB limit." });
            }

            using var ms = new MemoryStream((int)file.Length);
            await file.CopyToAsync(ms, ct);

            var outcome = await handler.UploadAsync(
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
            MediaLibraryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.UpdateMetadataAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("UpdateAdminMediaMetadata")
        .WithTags(ApiTags.AdminMedia);

        app.MapDelete(AdminMediaByIdRoute, async (
            Guid id,
            MediaLibraryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.DeleteAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("DeleteAdminMediaAsset")
        .WithTags(ApiTags.AdminMedia);

        app.MapGet(PublicMediaRoute, async (
            Guid id,
            MediaLibraryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.OpenStreamAsync(id, ct);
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
