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

namespace LangLab.Ai.Application.Features.Writing;

public sealed class WritingEndpoint : IEndpoint
{
    private const int DefaultReviewListLimit = 20;

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(string.Empty)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .RequireAuthenticatedUser()
            .WithTags(ApiTags.Ai);

        group.MapGet(AiRoutes.WritingReviewsRoute, async (
            int? limit,
            ListWritingReviewsQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var items = await handler.HandleAsync(httpContext.GetRequiredUserId(), limit ?? DefaultReviewListLimit, ct);
            return Results.Ok(items);
        })
        .RequireEntitlement(EntitlementKeys.AiWritingReview)
        .WithName("ListAiWritingReviews")
        .Produces<IReadOnlyList<WritingReviewSummaryDto>>(StatusCodes.Status200OK);

        group.MapPost(AiRoutes.WritingReviewsRoute, async (
            CreateWritingReviewRequest request,
            CreateWritingReviewCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), request, traceId, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{AiRoutes.WritingReviewsRoute}/{dto.Id}", dto));
        })
        .RequireEntitlement(EntitlementKeys.AiWritingReview)
        .RequireQuota(QuotaResourceKeys.AiTokens, AiAgentKeys.WritingCoach)
        .WithName("CreateAiWritingReview")
        .Produces<WritingReviewDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet(AiRoutes.WritingReviewByIdRoute, async (
            Guid id,
            GetWritingReviewQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireEntitlement(EntitlementKeys.AiWritingReview)
        .WithName("GetAiWritingReview")
        .Produces<WritingReviewDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
