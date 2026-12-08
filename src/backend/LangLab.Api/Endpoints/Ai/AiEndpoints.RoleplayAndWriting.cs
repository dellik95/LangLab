using LangLab.Ai.Application.Roleplay.Sessions;
using LangLab.Ai.Application.Roleplay.Summary;
using LangLab.Ai.Application.Roleplay.Turns;
using LangLab.Ai.Application.Roleplay;
using LangLab.Ai.Application.Writing;
using LangLab.Ai.Contracts;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Domain.Constants;

namespace LangLab.Api.Endpoints;

public static partial class AiEndpoints
{
    private static void MapRoleplayAndWritingEndpoints(RouteGroupBuilder group)
    {
        // --- AI Roleplay (#88 [AI1]) ---

        group.MapGet(RoleplayScenariosRoute, (
            string? language,
            string? locale,
            RoleplaySessionsHandler handler) =>
        {
            var items = handler.ListScenarios(language, locale);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("ListAiRoleplayScenarios")
        .Produces<IReadOnlyList<RoleplayScenarioDto>>(StatusCodes.Status200OK);

        group.MapGet(RoleplaysRoute, async (
            int? limit,
            RoleplaySessionsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var items = await handler.ListSessionsAsync(httpContext.GetRequiredUserId(), limit ?? 20, ct);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("ListAiRoleplaySessions")
        .Produces<IReadOnlyList<RoleplaySessionSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost(RoleplaysRoute, async (
            StartRoleplayRequest request,
            RoleplaySessionsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.StartSessionAsync(httpContext.GetRequiredUserId(), request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/ai/roleplays/{dto.Id}", dto));
        })
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("StartAiRoleplaySession")
        .Produces<RoleplaySessionDetailDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet(RoleplayByIdRoute, async (
            Guid id,
            RoleplaySessionsHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.GetSessionAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("GetAiRoleplaySession")
        .Produces<RoleplaySessionDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost(RoleplayMessagesRoute, async (
            Guid id,
            SendRoleplayMessageRequest request,
            RoleplayTurnHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.SendMessageAsync(httpContext.GetRequiredUserId(), id, request, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("SendAiRoleplayMessage")
        .Produces<SendRoleplayMessageResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost(RoleplayFinishRoute, async (
            Guid id,
            RoleplaySummaryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.FinishSessionAsync(httpContext.GetRequiredUserId(), id, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("FinishAiRoleplaySession")
        .Produces<RoleplaySessionDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- AI Writing Review (#89 [AI2]) ---

        group.MapGet(WritingReviewsRoute, async (
            int? limit,
            AiWritingReviewHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var items = await handler.ListReviewsAsync(httpContext.GetRequiredUserId(), limit ?? 20, ct);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiWritingReview)
        .WithName("ListAiWritingReviews")
        .Produces<IReadOnlyList<WritingReviewSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost(WritingReviewsRoute, async (
            CreateWritingReviewRequest request,
            AiWritingReviewHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.CreateReviewAsync(httpContext.GetRequiredUserId(), request, traceId, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/ai/writing-reviews/{dto.Id}", dto));
        })
        .RequireEntitlement(EntitlementKeys.AiWritingReview)
        .WithName("CreateAiWritingReview")
        .Produces<WritingReviewDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapGet(WritingReviewByIdRoute, async (
            Guid id,
            AiWritingReviewHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.GetReviewAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiWritingReview)
        .WithName("GetAiWritingReview")
        .Produces<WritingReviewDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
