using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Cms;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AdminCourseStudioEndpoints
{
    public const string ExtractSourceRoute = "/api/admin/cms/studio/extract-source";
    public const string GenerateCourseBlueprintRoute = "/api/admin/cms/studio/generate-course-blueprint";
    public const string CommitCourseBlueprintRoute = "/api/admin/cms/studio/commit-course-blueprint";
    public const string GenerateLessonBlocksRoute = "/api/admin/cms/studio/generate-lesson-blocks";
    public const string BlockTemplatesRoute = "/api/admin/cms/block-templates";
    public const string BlockTemplateByIdRoute = "/api/admin/cms/block-templates/{templateId:guid}";

    public static IEndpointRouteBuilder MapAdminCourseStudioEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost(ExtractSourceRoute, async (
            HttpRequest request,
            CourseStudioHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (!request.HasFormContentType)
            {
                return Results.BadRequest(new { detail = "Expected multipart/form-data with a 'file' field." });
            }

            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file is null || file.Length == 0)
            {
                return Results.BadRequest(new { detail = "Please attach a non-empty source file (.pptx, .docx, .pdf, .md, .txt)." });
            }

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            var outcome = await handler.ExtractSourceAsync(ms.ToArray(), file.FileName, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .DisableAntiforgery()
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ExtractStudioSourceDocument")
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(GenerateCourseBlueprintRoute, async (
            GenerateCourseBlueprintRequestDto request,
            ICurrentUser currentUser,
            CourseStudioHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminId) return Results.Unauthorized();
            var outcome = await handler.GenerateCourseBlueprintAsync(adminId, request, httpContext.TraceIdentifier, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GenerateAiCourseBlueprint")
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(CommitCourseBlueprintRoute, async (
            CommitCourseBlueprintRequestDto request,
            ICurrentUser currentUser,
            CourseStudioHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminId) return Results.Unauthorized();
            var outcome = await handler.CommitCourseBlueprintAsync(adminId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("CommitAiCourseBlueprint")
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(GenerateLessonBlocksRoute, async (
            GenerateLessonBlocksRequestDto request,
            ICurrentUser currentUser,
            CourseStudioHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminId) return Results.Unauthorized();
            var outcome = await handler.GenerateLessonBlocksAsync(adminId, request, httpContext.TraceIdentifier, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GenerateAiLessonBlocks")
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(BlockTemplatesRoute, async (
            string? targetLanguage,
            CourseStudioHandler handler,
            CancellationToken ct) =>
        {
            var items = await handler.ListBlockTemplatesAsync(targetLanguage, ct);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ListCustomBlockTemplates")
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(BlockTemplatesRoute, async (
            SaveCustomBlockTemplateRequestDto request,
            ICurrentUser currentUser,
            CourseStudioHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminId) return Results.Unauthorized();
            var outcome = await handler.CreateBlockTemplateAsync(adminId, request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{BlockTemplatesRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("CreateCustomBlockTemplate")
        .WithTags(ApiTags.AdminContentOps);

        app.MapDelete(BlockTemplateByIdRoute, async (
            Guid templateId,
            CourseStudioHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.DeleteBlockTemplateAsync(templateId, ct);
            return outcome.ToHttpResult(httpContext, _ => Results.NoContent());
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("DeleteCustomBlockTemplate")
        .WithTags(ApiTags.AdminContentOps);

        return app;
    }
}
