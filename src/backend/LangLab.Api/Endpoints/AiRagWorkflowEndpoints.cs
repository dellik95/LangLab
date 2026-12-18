using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Application.Workflows;
using LangLab.Ai.Contracts;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AiRagWorkflowEndpoints
{
    public const string KnowledgeSearchRoute = "/api/ai/knowledge/search";
    public const string ExplainAndPracticeWorkflowRoute = "/api/ai/workflows/explain-and-practice";
    public const string AdminKnowledgeReportRoute = "/api/admin/ai/knowledge/report";
    public const string AdminKnowledgeStatsRoute = "/api/admin/ai/knowledge/stats";
    public const string AdminKnowledgeReindexRoute = "/api/admin/ai/knowledge/reindex";

    public static IEndpointRouteBuilder MapAiRagWorkflowEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(KnowledgeSearchRoute, async (
            string query,
            string? targetLanguage,
            int? topK,
            ICurrentUser currentUser,
            IEntitlementChecker entitlements,
            KnowledgeRetrievalService retrieval,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var hasPremium = (await entitlements.CheckAsync(userId, EntitlementKeys.CoursesAllLevels, ct)).IsAllowed;
            var hits = await retrieval.SearchAsync(query, targetLanguage ?? "es", hasPremium, topK ?? 5, ct,
                useVectors: (await entitlements.CheckAsync(userId, EntitlementKeys.AiTutor, ct)).IsAllowed);
            return Results.Ok(hits);
        })
        .RequireAuthorization()
        .WithName("SearchAiKnowledge")
        .WithTags(ApiTags.Ai);

        app.MapPost(ExplainAndPracticeWorkflowRoute, async (
            ExplainAndPracticeWorkflowRequest request,
            ICurrentUser currentUser,
            IEntitlementChecker entitlements,
            AgentWorkflowCoordinator coordinator,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var hasPremium = (await entitlements.CheckAsync(userId, EntitlementKeys.CoursesAllLevels, ct)).IsAllowed;
            var outcome = await coordinator.ExecuteExplainAndPracticeAsync(
                userId,
                hasPremium,
                request,
                httpContext.TraceIdentifier,
                ct,
                allowGeneration: (await entitlements.CheckAsync(userId, EntitlementKeys.AiTutor, ct)).IsAllowed
                    && (await entitlements.CheckAsync(userId, EntitlementKeys.AiExerciseGenerator, ct)).IsAllowed);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("RunExplainAndPracticeWorkflow")
        .WithTags(ApiTags.Ai);

        app.MapGet(AdminKnowledgeReportRoute, async (KnowledgeDiagnostics diagnostics, CancellationToken ct) =>
            Results.Ok(await diagnostics.ReadAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAi);

        app.MapGet(AdminKnowledgeStatsRoute, async (
            KnowledgeRetrievalService retrieval,
            CancellationToken ct) => Results.Ok(await retrieval.GetStatsAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAi);

        app.MapPost(AdminKnowledgeReindexRoute, async (KnowledgeReindexHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAi);

        return app;
    }
}
