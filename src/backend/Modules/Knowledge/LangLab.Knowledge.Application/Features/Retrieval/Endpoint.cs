using LangLab.Knowledge.Application.Common;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Knowledge.Application.Features.Retrieval;

public sealed class RetrievalEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(KnowledgeRoutes.KnowledgeSearchRoute, async (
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

        app.MapGet(KnowledgeRoutes.AdminKnowledgeReportRoute, async (KnowledgeDiagnostics diagnostics, CancellationToken ct) =>
            Results.Ok(await diagnostics.ReadAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAi);

        app.MapGet(KnowledgeRoutes.AdminKnowledgeStatsRoute, async (
            KnowledgeRetrievalService retrieval,
            CancellationToken ct) => Results.Ok(await retrieval.GetStatsAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAi);

        app.MapPost(KnowledgeRoutes.AdminKnowledgeReindexRoute, async (KnowledgeReindexHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.HandleAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAi);
    }
}
