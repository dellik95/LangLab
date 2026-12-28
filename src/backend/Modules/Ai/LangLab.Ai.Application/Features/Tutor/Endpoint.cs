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

namespace LangLab.Ai.Application.Features.Tutor;

public sealed class TutorEndpoint : IEndpoint
{
    private const int DefaultConversationListLimit = 25;

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(string.Empty)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .RequireAuthenticatedUser()
            .WithTags(ApiTags.Ai);

        group.MapGet(AiRoutes.ConversationsRoute, async (
            int? limit,
            ListConversationsQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var items = await handler.HandleAsync(httpContext.GetRequiredUserId(), limit ?? DefaultConversationListLimit, ct);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("ListAiConversations")
        .Produces<IReadOnlyList<AiConversationSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost(AiRoutes.ConversationsRoute, async (
            CreateAiConversationRequest? request,
            IUserLearningContextReader contextReader,
            CreateConversationCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var userId = httpContext.GetRequiredUserId();
            var effectiveRequest = request ?? new CreateAiConversationRequest();
            if (string.IsNullOrWhiteSpace(effectiveRequest.LevelCode) || string.IsNullOrWhiteSpace(effectiveRequest.TargetLanguage))
            {
                var userCtx = await contextReader.GetAsync(userId, effectiveRequest.TargetLanguage, ct);
                effectiveRequest = effectiveRequest with
                {
                    TargetLanguage = string.IsNullOrWhiteSpace(effectiveRequest.TargetLanguage) ? userCtx.ActiveTargetLanguage : effectiveRequest.TargetLanguage,
                    LevelCode = string.IsNullOrWhiteSpace(effectiveRequest.LevelCode) ? userCtx.LevelCode : effectiveRequest.LevelCode
                };
            }

            var outcome = await handler.HandleAsync(userId, effectiveRequest, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{AiRoutes.ConversationsRoute}/{dto.Id}", dto));
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("CreateAiConversation")
        .Produces<AiConversationSummaryDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet(AiRoutes.ConversationMessagesRoute, async (
            Guid id,
            GetConversationQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("GetAiConversationMessages")
        .Produces<AiConversationDetailDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost(AiRoutes.ConversationMessagesRoute, async (
            Guid id,
            SendTutorMessageRequest request,
            SendMessageCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var headerIdempotencyKey = httpContext.Request.Headers[ApiHeaders.IdempotencyKey].FirstOrDefault();
            var effectiveRequest = string.IsNullOrWhiteSpace(request.ClientMessageId) && !string.IsNullOrWhiteSpace(headerIdempotencyKey)
                ? request with { ClientMessageId = headerIdempotencyKey.Trim() }
                : request;

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, effectiveRequest, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .RequireQuota(QuotaResourceKeys.AiTokens, AiAgentKeys.Tutor)
        .WithName("SendAiTutorMessage")
        .Produces<SendTutorMessageResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete(AiRoutes.ConversationByIdRoute, async (
            Guid id,
            DeleteConversationCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireEntitlement(EntitlementKeys.AiTutor)
        .WithName("DeleteAiConversation")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
