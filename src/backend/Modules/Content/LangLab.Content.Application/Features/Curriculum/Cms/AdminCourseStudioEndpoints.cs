using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts;

namespace LangLab.Content.Application.Features.Curriculum.Cms;

public sealed class AdminCourseStudioEndpoints : IEndpoint
{
    public const string ExtractSourceRoute = "/api/admin/cms/studio/extract-source";
    public const string GenerateCourseBlueprintRoute = "/api/admin/cms/studio/generate-course-blueprint";
    public const string CommitCourseBlueprintRoute = "/api/admin/cms/studio/commit-course-blueprint";
    public const string GenerateLessonBlocksRoute = "/api/admin/cms/studio/generate-lesson-blocks";
    public const string BlockTemplatesRoute = "/api/admin/cms/block-templates";
    public const string BlockTemplateByIdRoute = "/api/admin/cms/block-templates/{templateId:guid}";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapAdminCourseStudioEndpoints(app);

    private static IEndpointRouteBuilder MapAdminCourseStudioEndpoints(IEndpointRouteBuilder app)
    {
        app.MapPost(ExtractSourceRoute, async (
            HttpRequest request,
            ExtractSourceQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var (upload, error) = await MultipartUpload.ReadAsync(request, isMedia: false, maxFileSizeBytes: null, ct);
            if (upload is null) return ApiOutcomeMapper.InvalidRequest(httpContext, error);
            var file = upload.File;

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            var outcome = await handler.HandleAsync(ms.ToArray(), file.FileName, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .DisableAntiforgery()
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ExtractStudioSourceDocument")
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(GenerateCourseBlueprintRoute, async (
            GenerateCourseBlueprintRequestDto request,
            ICurrentUser currentUser,
            GenerateCourseBlueprintCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(adminId, request, httpContext.TraceIdentifier, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GenerateAiCourseBlueprint")
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(CommitCourseBlueprintRoute, async (
            CommitCourseBlueprintRequestDto request,
            ICurrentUser currentUser,
            CommitCourseBlueprintCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(adminId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("CommitAiCourseBlueprint")
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(GenerateLessonBlocksRoute, async (
            GenerateLessonBlocksRequestDto request,
            ICurrentUser currentUser,
            GenerateLessonBlocksCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(adminId, request, httpContext.TraceIdentifier, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GenerateAiLessonBlocks")
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(BlockTemplatesRoute, async (
            string? targetLanguage,
            ListBlockTemplatesQueryHandler handler,
            CancellationToken ct) =>
        {
            var items = await handler.HandleAsync(targetLanguage, ct);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ListCustomBlockTemplates")
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(BlockTemplatesRoute, async (
            SaveCustomBlockTemplateRequestDto request,
            ICurrentUser currentUser,
            CreateBlockTemplateCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(adminId, request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{BlockTemplatesRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("CreateCustomBlockTemplate")
        .WithTags(ApiTags.AdminContentOps);

        app.MapDelete(BlockTemplateByIdRoute, async (
            Guid templateId,
            DeleteBlockTemplateCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(templateId, ct);
            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("DeleteCustomBlockTemplate")
        .WithTags(ApiTags.AdminContentOps);

        return app;
    }
}

