using LangLab.Ai.Application.Admin;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AdminAiEndpoints
{
    public const string AgentsRoute = "/api/admin/ai/agents";
    public const string AgentDetailRoute = "/api/admin/ai/agents/{agentKey}";
    public const string AgentVersionsRoute = "/api/admin/ai/agents/{agentKey}/versions";
    public const string AgentVersionByIdRoute = "/api/admin/ai/agents/{agentKey}/versions/{versionId:guid}";
    public const string AgentToggleRoute = "/api/admin/ai/agents/{agentKey}/toggle";
    public const string AgentEvaluateRoute = "/api/admin/ai/agents/{agentKey}/versions/{versionId:guid}/evaluate";
    public const string AgentPublishRoute = "/api/admin/ai/agents/{agentKey}/versions/{versionId:guid}/publish";
    public const string AgentRollbackRoute = "/api/admin/ai/agents/{agentKey}/rollback";
    public const string PlaygroundRunRoute = "/api/admin/ai/playground/run";
    public const string UsageSummaryRoute = "/api/admin/ai/usage/summary";
    public const string ExecutionLogsRoute = "/api/admin/ai/logs";
    public const string SafetyReportsRoute = "/api/admin/ai/reports";
    public const string SafetyReportByIdRoute = "/api/admin/ai/reports/{reportId:guid}";

    public static IEndpointRouteBuilder MapAdminAiEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapTranslationAdministration();
        app.MapGet(AgentsRoute, async (AdminAiAgentsHandler handler, CancellationToken ct) =>
        {
            var items = await handler.ListAgentsAsync(ct);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminAiAgents")
        .WithTags(ApiTags.AdminAi)
        .Produces<IReadOnlyList<AdminAiAgentSummaryDto>>(StatusCodes.Status200OK);

        app.MapGet(AgentDetailRoute, async (
            string agentKey,
            AdminAiAgentsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.GetAgentDetailAsync(agentKey, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminAiAgentDetail")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAgentDetailDto>(StatusCodes.Status200OK);

        app.MapPost(AgentVersionsRoute, async (
            string agentKey,
            CreateAgentVersionRequest request,
            ICurrentUser currentUser,
            AdminAiAgentsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminUserId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.CreateVersionAsync(agentKey, request, adminUserId, ct);
            return outcome.ToHttpResult(httpContext, created => Results.Created($"/api/admin/ai/agents/{created.AgentKey}/versions/{created.Id}", created));
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("CreateAdminAiAgentVersion")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAgentVersionDto>(StatusCodes.Status201Created);

        app.MapPut(AgentVersionByIdRoute, async (
            string agentKey,
            Guid versionId,
            CreateAgentVersionRequest request,
            AdminAiAgentsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.UpdateDraftVersionAsync(agentKey, versionId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("UpdateAdminAiAgentDraftVersion")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAgentVersionDto>(StatusCodes.Status200OK);

        app.MapPatch(AgentToggleRoute, async (
            string agentKey,
            ToggleAgentRequest request,
            AdminAiAgentsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.ToggleAgentAsync(agentKey, request.IsEnabled, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("ToggleAdminAiAgent")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiAgentSummaryDto>(StatusCodes.Status200OK);

        app.MapPost(AgentEvaluateRoute, async (
            string agentKey,
            Guid versionId,
            EvaluateAgentVersionRequest? request,
            ICurrentUser currentUser,
            AdminAiPlaygroundHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminUserId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.EvaluateVersionAsync(
                agentKey,
                versionId,
                request ?? new EvaluateAgentVersionRequest(),
                adminUserId,
                ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("EvaluateAdminAiAgentVersion")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAgentEvalRunDto>(StatusCodes.Status200OK);

        app.MapPost(AgentPublishRoute, async (
            string agentKey,
            Guid versionId,
            ICurrentUser currentUser,
            AdminAiAgentsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminUserId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.PublishVersionAsync(agentKey, versionId, adminUserId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("PublishAdminAiAgentVersion")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAgentVersionDto>(StatusCodes.Status200OK);

        app.MapPost(AgentRollbackRoute, async (
            string agentKey,
            RollbackAgentRequest? request,
            ICurrentUser currentUser,
            AdminAiAgentsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminUserId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.RollbackAgentAsync(agentKey, request?.TargetVersionId, adminUserId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("RollbackAdminAiAgent")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAgentVersionDto>(StatusCodes.Status200OK);

        app.MapPost(PlaygroundRunRoute, async (
            PlaygroundRunRequest request,
            ICurrentUser currentUser,
            AdminAiPlaygroundHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminUserId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.RunPlaygroundAsync(request, adminUserId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("RunAdminAiPlayground")
        .WithTags(ApiTags.AdminAi)
        .Produces<PlaygroundRunResultDto>(StatusCodes.Status200OK);

        app.MapGet(UsageSummaryRoute, async (
            string? period,
            string? agentKey,
            string? targetLanguage,
            AdminAiAnalyticsHandler handler,
            CancellationToken ct) =>
        {
            var summary = await handler.GetUsageSummaryAsync(period, agentKey, targetLanguage, ct);
            return Results.Ok(summary);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminAiUsageSummary")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiUsageSummaryDto>(StatusCodes.Status200OK);

        app.MapGet(ExecutionLogsRoute, async (
            string? period,
            string? agentKey,
            string? targetLanguage,
            string? status,
            string? traceId,
            int? page,
            int? pageSize,
            AdminAiAnalyticsHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.QueryLogsAsync(
                period,
                agentKey,
                targetLanguage,
                status,
                traceId,
                page ?? 1,
                pageSize ?? 25,
                ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminAiExecutionLogs")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiExecutionLogsPageDto>(StatusCodes.Status200OK);

        app.MapGet(SafetyReportsRoute, async (
            string? status,
            string? agentKey,
            int? page,
            int? pageSize,
            AdminAiAnalyticsHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.QuerySafetyReportsAsync(
                status,
                agentKey,
                page ?? 1,
                pageSize ?? 25,
                ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminAiSafetyReports")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiSafetyReportsPageDto>(StatusCodes.Status200OK);

        app.MapPatch(SafetyReportByIdRoute, async (
            Guid reportId,
            UpdateAiSafetyReportStatusRequest request,
            ICurrentUser currentUser,
            AdminAiAnalyticsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminUserId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.UpdateSafetyReportStatusAsync(reportId, request, adminUserId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("UpdateAdminAiSafetyReportStatus")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiSafetyReportDto>(StatusCodes.Status200OK);

        return app;
    }
}
