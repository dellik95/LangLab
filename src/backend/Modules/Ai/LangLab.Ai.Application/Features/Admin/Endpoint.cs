using LangLab.Ai.Application.Common;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Ai.Application.Features.Admin;

public sealed class AdminAiEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(AiRoutes.AgentsRoute, async (ListAgentsQueryHandler handler, CancellationToken ct) =>
        {
            var items = await handler.HandleAsync(ct);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminAiAgents")
        .WithTags(ApiTags.AdminAi)
        .Produces<IReadOnlyList<AdminAiAgentSummaryDto>>(StatusCodes.Status200OK);

        app.MapGet(AiRoutes.RuntimeRoute, async (GetRuntimeConfigQueryHandler handler, CancellationToken ct) =>
        {
            var runtime = await handler.HandleAsync(ct);
            return Results.Ok(runtime);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminAiRuntime")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiRuntimeDto>(StatusCodes.Status200OK);

        app.MapPost(AiRoutes.PullOllamaModelRoute, async (
            PullOllamaModelRequest request,
            PullOllamaModelCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("PullAdminAiOllamaModel")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiModelActionResultDto>(StatusCodes.Status200OK);

        app.MapDelete(AiRoutes.DeleteOllamaModelRoute, async (
            string model,
            DeleteOllamaModelCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(model, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("DeleteAdminAiOllamaModel")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiModelActionResultDto>(StatusCodes.Status200OK);

        app.MapPost(AiRoutes.CreateAzureDeploymentRoute, async (
            CreateAzureDeploymentRequest request,
            CreateAzureDeploymentCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("CreateAdminAiAzureDeployment")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiModelActionResultDto>(StatusCodes.Status200OK);

        app.MapPut(AiRoutes.SetDefaultModelRoute, async (
            SetDefaultAiModelRequest request,
            SetDefaultAiModelCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("SetAdminAiDefaultModel")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiRuntimeDto>(StatusCodes.Status200OK);

        app.MapGet(AiRoutes.AgentDetailRoute, async (
            string agentKey,
            GetAgentDetailQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(agentKey, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminAiAgentDetail")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAgentDetailDto>(StatusCodes.Status200OK);

        app.MapPost(AiRoutes.AgentVersionsRoute, async (
            string agentKey,
            CreateAgentVersionRequest request,
            ICurrentUser currentUser,
            CreateVersionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminUserId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(agentKey, request, adminUserId, ct);
            return outcome.ToHttpResult(httpContext, created => Results.Created($"/api/admin/ai/agents/{created.AgentKey}/versions/{created.Id}", created));
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("CreateAdminAiAgentVersion")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAgentVersionDto>(StatusCodes.Status201Created);

        app.MapPut(AiRoutes.AgentVersionByIdRoute, async (
            string agentKey,
            Guid versionId,
            CreateAgentVersionRequest request,
            UpdateDraftVersionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(agentKey, versionId, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("UpdateAdminAiAgentDraftVersion")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAgentVersionDto>(StatusCodes.Status200OK);

        app.MapPatch(AiRoutes.AgentToggleRoute, async (
            string agentKey,
            ToggleAgentRequest request,
            ToggleAgentCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(agentKey, request.IsEnabled, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("ToggleAdminAiAgent")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiAgentSummaryDto>(StatusCodes.Status200OK);

        app.MapPost(AiRoutes.AgentEvaluateRoute, async (
            string agentKey,
            Guid versionId,
            EvaluateAgentVersionRequest? request,
            ICurrentUser currentUser,
            EvaluateVersionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminUserId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(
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

        app.MapPost(AiRoutes.AgentPublishRoute, async (
            string agentKey,
            Guid versionId,
            ICurrentUser currentUser,
            PublishVersionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminUserId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(agentKey, versionId, adminUserId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("PublishAdminAiAgentVersion")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAgentVersionDto>(StatusCodes.Status200OK);

        app.MapPost(AiRoutes.AgentRollbackRoute, async (
            string agentKey,
            RollbackAgentRequest? request,
            ICurrentUser currentUser,
            RollbackAgentCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminUserId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(agentKey, request?.TargetVersionId, adminUserId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("RollbackAdminAiAgent")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAgentVersionDto>(StatusCodes.Status200OK);

        app.MapPost(AiRoutes.PlaygroundRunRoute, async (
            PlaygroundRunRequest request,
            ICurrentUser currentUser,
            RunPlaygroundCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminUserId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(request, adminUserId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("RunAdminAiPlayground")
        .WithTags(ApiTags.AdminAi)
        .Produces<PlaygroundRunResultDto>(StatusCodes.Status200OK);

        app.MapGet(AiRoutes.UsageSummaryRoute, async (
            string? period,
            string? agentKey,
            string? targetLanguage,
            GetUsageSummaryQueryHandler handler,
            CancellationToken ct) =>
        {
            var summary = await handler.HandleAsync(period, agentKey, targetLanguage, ct);
            return Results.Ok(summary);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminAiUsageSummary")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiUsageSummaryDto>(StatusCodes.Status200OK);

        app.MapGet(AiRoutes.ExecutionLogsRoute, async (
            string? period,
            string? agentKey,
            string? targetLanguage,
            string? status,
            string? traceId,
            int? page,
            int? pageSize,
            QueryLogsQueryHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(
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

        app.MapGet(AiRoutes.SafetyReportsRoute, async (
            string? status,
            string? agentKey,
            int? page,
            int? pageSize,
            QuerySafetyReportsQueryHandler handler,
            CancellationToken ct) =>
        {
            var result = await handler.HandleAsync(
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

        app.MapPatch(AiRoutes.SafetyReportByIdRoute, async (
            Guid reportId,
            UpdateAiSafetyReportStatusRequest request,
            ICurrentUser currentUser,
            UpdateSafetyReportStatusCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } adminUserId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.HandleAsync(reportId, request, adminUserId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("UpdateAdminAiSafetyReportStatus")
        .WithTags(ApiTags.AdminAi)
        .Produces<AdminAiSafetyReportDto>(StatusCodes.Status200OK);
    }
}
