using LangLab.Ai.Application.Common;
using LangLab.Ai.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Ai.Application.Features.Workflows;

public sealed class WorkflowsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost(AiRoutes.ExplainAndPracticeWorkflowRoute, async (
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
    }
}
