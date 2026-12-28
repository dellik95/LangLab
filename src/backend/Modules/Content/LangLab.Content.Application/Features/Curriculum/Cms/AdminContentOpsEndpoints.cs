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

public sealed class AdminContentOpsEndpoints : IEndpoint
{
    public const string ExportCourseRoute = "/api/admin/content/courses/{courseId:guid}/export";
    public const string ImportCourseRoute = "/api/admin/content/import";
    public const string ImportJobsRoute = "/api/admin/content/import-jobs";
    public const string ContentHealthRoute = "/api/admin/content/health";
    public const string ContentReportsRoute = "/api/admin/content/reports";
    public const string ContentReportByIdRoute = "/api/admin/content/reports/{reportId:guid}";
    public const string StudentLessonReportRoute = "/api/lessons/{lessonId:guid}/reports";
    public const string StudentLessonReportScreenshotRoute = "/api/lessons/{lessonId:guid}/reports/screenshots";
    public const string IssueAttachmentBinaryRoute = "/api/content/issue-attachments/{attachmentId:guid}";

    public void MapEndpoint(IEndpointRouteBuilder app) => MapAdminContentOpsEndpoints(app);

    private static IEndpointRouteBuilder MapAdminContentOpsEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(ExportCourseRoute, async (
            Guid courseId,
            ExportCourseQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(courseId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ExportAdminCoursePackage")
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(ImportCourseRoute, async (
            ImportCoursePackageRequest request,
            ICurrentUser currentUser,
            ImportCoursePackageCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(request, adminId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ImportAdminCoursePackage")
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(ImportJobsRoute, async (
            int? limit,
            ListContentImportJobsQueryHandler handler,
            CancellationToken ct) =>
        {
            var jobs = await handler.HandleAsync(limit ?? 20, ct);
            return Results.Ok(jobs);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminContentImportJobs")
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(ContentHealthRoute, async (
            string? targetLanguage,
            GetHealthSummaryQueryHandler handler,
            CancellationToken ct) =>
        {
            var health = await handler.HandleAsync(targetLanguage, ct);
            return Results.Ok(health);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminContentHealth")
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(ContentReportsRoute, async (
            string? status,
            string? targetLanguage,
            int? page,
            int? pageSize,
            QueryIssuesQueryHandler handler,
            CancellationToken ct) =>
        {
            var pageResult = await handler.HandleAsync(status, targetLanguage, page ?? 1, pageSize ?? 25, ct);
            return Results.Ok(pageResult);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminContentIssueReports")
        .WithTags(ApiTags.AdminContentOps);

        app.MapPatch(ContentReportByIdRoute, async (
            Guid reportId,
            UpdateContentIssueStatusRequest request,
            ICurrentUser currentUser,
            UpdateIssueStatusCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(reportId, request, adminId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("UpdateAdminContentIssueReport")
        .WithTags(ApiTags.AdminContentOps);

        // Student & staff endpoint: Upload screenshot image for a lesson issue report
        app.MapPost(StudentLessonReportScreenshotRoute, async (
            Guid lessonId,
            HttpRequest request,
            ICurrentUser currentUser,
            UploadIssueScreenshotCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var (upload, error) = await MultipartUpload.ReadAsync(
                request,
                isMedia: true,
                maxFileSizeBytes: ContentIssueAttachments.MaxScreenshotSizeBytes,
                ct);
            if (upload is null) return ApiOutcomeMapper.InvalidRequest(httpContext, error);

            using var ms = new MemoryStream((int)upload.File.Length);
            await upload.File.CopyToAsync(ms, ct);

            var outcome = await handler.HandleAsync(
                lessonId,
                ms.ToArray(),
                upload.File.FileName,
                upload.File.ContentType,
                userId,
                ct);

            return outcome.ToHttpResult(httpContext, created => Results.Created(created.Url, created));
        })
        .RequireAuthorization()
        .DisableAntiforgery()
        .WithName("UploadLessonIssueScreenshot")
        .WithTags(ApiTags.AdminContentOps)
        .Produces<ContentIssueAttachmentDto>(StatusCodes.Status201Created);

        // Serve user-uploaded issue attachment images (kept completely separate from the lesson Media Library)
        app.MapGet(IssueAttachmentBinaryRoute, async (
            Guid attachmentId,
            GetIssueAttachmentQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(attachmentId, ct);
            return outcome.ToHttpResult(httpContext, attachment =>
            {
                httpContext.Response.Headers.CacheControl = "private, max-age=86400";
                httpContext.Response.Headers["X-Content-Type-Options"] = "nosniff";
                return Results.File(attachment.ContentBytes, attachment.MimeType);
            });
        })
        .AllowAnonymous()
        .WithName("GetContentIssueAttachmentBinary")
        .WithTags(ApiTags.AdminContentOps);

        // Student endpoint (#87 [H04]): Report typo / translation error in a lesson
        app.MapPost(StudentLessonReportRoute, async (
            Guid lessonId,
            ReportContentIssueRequest request,
            ICurrentUser currentUser,
            ReportLessonIssueCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } studentId) return Results.Unauthorized();
            var outcome = await handler.HandleAsync(lessonId, request, studentId, ct);
            return outcome.ToHttpResult(httpContext, created => Results.Created($"/api/admin/content/reports/{created.Id}", created));
        })
        .RequireAuthorization()
        .WithName("ReportStudentLessonIssue")
        .WithTags(ApiTags.AdminContentOps);

        return app;
    }
}

