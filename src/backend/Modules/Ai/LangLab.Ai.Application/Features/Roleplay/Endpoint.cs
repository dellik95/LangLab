using LangLab.Ai.Application.Common;
using LangLab.Ai.Application.Features.Roleplay.Sessions;
using LangLab.Ai.Application.Features.Roleplay.Summary;
using LangLab.Ai.Application.Features.Roleplay.Turns;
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

namespace LangLab.Ai.Application.Features.Roleplay;

public sealed class RoleplayEndpoint : IEndpoint
{
    private const int DefaultSessionListLimit = 20;

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(string.Empty)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .RequireAuthenticatedUser()
            .WithTags(ApiTags.Ai);

        group.MapGet(AiRoutes.RoleplayScenariosRoute, async (
            string? language,
            string? locale,
            ListScenariosQueryHandler handler) =>
        {
            var items = await handler.HandleAsync(language, locale);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("ListAiRoleplayScenarios")
        .Produces<IReadOnlyList<RoleplayScenarioDto>>(StatusCodes.Status200OK);

        group.MapGet(AiRoutes.RoleplaysRoute, async (
            int? limit,
            ListSessionsQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var items = await handler.HandleAsync(httpContext.GetRequiredUserId(), limit ?? DefaultSessionListLimit, ct);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("ListAiRoleplaySessions")
        .Produces<IReadOnlyList<RoleplaySessionSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost(AiRoutes.RoleplaysRoute, async (
            StartRoleplayRequest request,
            StartRoleplaySessionCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{AiRoutes.RoleplaysRoute}/{dto.Id}", dto));
        })
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("StartAiRoleplaySession")
        .Produces<RoleplaySessionDetailDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet(AiRoutes.RoleplayByIdRoute, async (
            Guid id,
            GetRoleplaySessionQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .WithName("GetAiRoleplaySession")
        .Produces<RoleplaySessionDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost(AiRoutes.RoleplayMessagesRoute, async (
            Guid id,
            SendRoleplayMessageRequest request,
            RoleplayTurnHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, request, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .RequireQuota(QuotaResourceKeys.AiTokens, AiAgentKeys.Roleplay)
        .WithName("SendAiRoleplayMessage")
        .Produces<SendRoleplayMessageResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost(AiRoutes.RoleplayFinishRoute, async (
            Guid id,
            RoleplaySummaryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiRoleplay)
        .RequireQuota(QuotaResourceKeys.AiTokens, AiAgentKeys.Roleplay)
        .WithName("FinishAiRoleplaySession")
        .Produces<RoleplaySessionDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
