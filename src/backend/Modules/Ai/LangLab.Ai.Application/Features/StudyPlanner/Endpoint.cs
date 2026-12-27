using LangLab.Ai.Application.Common;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Ai.Application.Features.StudyPlanner;

public sealed class StudyPlannerEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(string.Empty)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .RequireAuthenticatedUser()
            .WithTags(ApiTags.Ai);

        group.MapGet(AiRoutes.CurrentStudyPlanRoute, async (
            string? language,
            IUserLearningContextReader contextReader,
            GetCurrentStudyPlanQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var userId = httpContext.GetRequiredUserId();
            var ctx = await contextReader.GetAsync(userId, language, ct);
            var overview = await handler.HandleAsync(userId, ctx.ActiveTargetLanguage, ct);
            return Results.Ok(overview);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("GetCurrentStudyPlan")
        .Produces<StudyPlansOverviewDto>(StatusCodes.Status200OK);

        group.MapPost(AiRoutes.GenerateStudyPlanRoute, async (
            GenerateStudyPlanRequest? request,
            IUserLearningContextReader contextReader,
            GenerateStudyPlanCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var userId = httpContext.GetRequiredUserId();
            var req = request ?? new GenerateStudyPlanRequest();
            var ctx = await contextReader.GetAsync(userId, req.TargetLanguage, ct);
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(
                userId,
                req,
                ctx.DailyGoalPoints,
                ctx.ActiveTargetLanguage,
                traceId,
                ct,
                ctx.Goals,
                ctx.Interests);
            return outcome.ToHttpResult(httpContext, dto => Results.Created(AiRoutes.CurrentStudyPlanRoute, dto));
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .RequireQuota(QuotaResourceKeys.AiTokens, AiAgentKeys.StudyPlanner)
        .WithName("GenerateStudyPlan")
        .Produces<StudyPlansOverviewDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPost(AiRoutes.AcceptStudyPlanRoute, async (
            Guid id,
            AcceptStudyPlanCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("AcceptStudyPlan")
        .Produces<StudyPlansOverviewDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost(AiRoutes.ToggleStudyPlanItemRoute, async (
            Guid itemId,
            ToggleStudyPlanItemCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), itemId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("ToggleStudyPlanItem")
        .Produces<StudyPlanItemDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
