using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Application.Cms;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AdminContentOpsEndpoints
{
    public const string ExportCourseRoute = "/api/admin/content/courses/{courseId:guid}/export";
    public const string ImportCourseRoute = "/api/admin/content/import";
    public const string ImportJobsRoute = "/api/admin/content/import-jobs";
    public const string ContentHealthRoute = "/api/admin/content/health";
    public const string ContentReportsRoute = "/api/admin/content/reports";
    public const string ContentReportByIdRoute = "/api/admin/content/reports/{reportId:guid}";
    public const string StudentLessonReportRoute = "/api/lessons/{lessonId:guid}/reports";

    public static IEndpointRouteBuilder MapAdminContentOpsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(ExportCourseRoute, async (
            Guid courseId,
            ContentImportExportHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.ExportCourseAsync(courseId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ExportAdminCoursePackage")
        .WithTags(ApiTags.AdminContentOps);

        app.MapPost(ImportCourseRoute, async (
            ImportCoursePackageRequest request,
            ICurrentUser currentUser,
            ContentImportExportHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminId) return Results.Unauthorized();
            var outcome = await handler.ImportCoursePackageAsync(request, adminId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("ImportAdminCoursePackage")
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(ImportJobsRoute, async (
            int? limit,
            ContentImportExportHandler handler,
            CancellationToken ct) =>
        {
            var jobs = await handler.ListJobsAsync(limit ?? 20, ct);
            return Results.Ok(jobs);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminContentImportJobs")
        .WithTags(ApiTags.AdminContentOps);

        app.MapGet(ContentHealthRoute, async (
            string? targetLanguage,
            ContentIssuesHandler handler,
            CancellationToken ct) =>
        {
            var health = await handler.GetHealthSummaryAsync(targetLanguage, ct);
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
            ContentIssuesHandler handler,
            CancellationToken ct) =>
        {
            var pageResult = await handler.QueryIssuesAsync(status, targetLanguage, page ?? 1, pageSize ?? 25, ct);
            return Results.Ok(pageResult);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("GetAdminContentIssueReports")
        .WithTags(ApiTags.AdminContentOps);

        app.MapPatch(ContentReportByIdRoute, async (
            Guid reportId,
            UpdateContentIssueStatusRequest request,
            ICurrentUser currentUser,
            ContentIssuesHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminId) return Results.Unauthorized();
            var outcome = await handler.UpdateIssueStatusAsync(reportId, request, adminId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.ContentEdit)
        .WithName("UpdateAdminContentIssueReport")
        .WithTags(ApiTags.AdminContentOps);

        // Student endpoint (#87 [H04]): Report typo / translation error in a lesson
        app.MapPost(StudentLessonReportRoute, async (
            Guid lessonId,
            ReportContentIssueRequest request,
            ICurrentUser currentUser,
            ContentIssuesHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } studentId) return Results.Unauthorized();
            var outcome = await handler.ReportLessonIssueAsync(lessonId, request, studentId, ct);
            return outcome.ToHttpResult(httpContext, created => Results.Created($"/api/admin/content/reports/{created.Id}", created));
        })
        .RequireAuthorization()
        .WithName("ReportStudentLessonIssue")
        .WithTags(ApiTags.AdminContentOps);

        return app;
    }
}
