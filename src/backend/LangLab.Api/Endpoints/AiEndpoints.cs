using LangLab.Ai.Application.Safety;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Contracts;
using LangLab.Ai.Domain.Constants;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Identity.Contracts;

namespace LangLab.Api.Endpoints;

public static class AiEndpoints
{
    public const string TranslationsRoute = "/api/ai/translations";
    public const string TranslateAliasRoute = "/api/ai/translate";
    public const string MyTranslationsRoute = "/api/me/translations";
    public const string MyTranslationByIdRoute = "/api/me/translations/{id:guid}";
    public const string QuotaRoute = "/api/ai/quota";
    public const string ReportsRoute = "/api/ai/reports";

    public static IEndpointRouteBuilder MapAiEndpoints(this IEndpointRouteBuilder app)
    {
        async Task<IResult> HandleTranslateAsync(
            TranslateTextRequest request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            ContextualTranslatorHandler handler,
            HttpContext httpContext,
            CancellationToken ct)
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var headerIdempotencyKey = httpContext.Request.Headers[ApiHeaders.IdempotencyKey].FirstOrDefault();
            var effectiveRequest = string.IsNullOrWhiteSpace(request.RequestId) && !string.IsNullOrWhiteSpace(headerIdempotencyKey)
                ? request with { RequestId = headerIdempotencyKey.Trim() }
                : request;

            if (string.IsNullOrWhiteSpace(effectiveRequest.LevelCode))
            {
                var userCtx = await contextReader.GetAsync(userId, targetLanguageOverride: null, ct);
                effectiveRequest = effectiveRequest with { LevelCode = userCtx.LevelCode };
            }

            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var outcome = await handler.TranslateAsync(userId, effectiveRequest, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        }

        app.MapPost(TranslationsRoute, HandleTranslateAsync)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .WithName("CreateAiTranslation")
            .WithTags(ApiTags.Ai)
            .Produces<TranslationResultDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapPost(TranslateAliasRoute, HandleTranslateAsync)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .WithName("TranslateWithAi")
            .WithTags(ApiTags.Ai)
            .Produces<TranslationResultDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        app.MapGet(MyTranslationsRoute, async (
            int? limit,
            ICurrentUser currentUser,
            ContextualTranslatorHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var history = await handler.GetHistoryAsync(userId, limit ?? 20, ct);
            return Results.Ok(history);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyTranslations")
        .WithTags(ApiTags.Ai)
        .Produces<IReadOnlyList<TranslationHistoryItemDto>>(StatusCodes.Status200OK);

        app.MapDelete(MyTranslationByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            ContextualTranslatorHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.DeleteHistoryItemAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("DeleteMyTranslation")
        .WithTags(ApiTags.Ai)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(QuotaRoute, async (
            string? agentKey,
            ICurrentUser currentUser,
            ContextualTranslatorHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var quota = await handler.GetQuotaSummaryAsync(
                userId,
                string.IsNullOrWhiteSpace(agentKey) ? AiAgentKeys.Translator : agentKey,
                ct);
            return Results.Ok(quota);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetAiQuota")
        .WithTags(ApiTags.Ai)
        .Produces<AiQuotaSummaryDto>(StatusCodes.Status200OK);

        app.MapPost(ReportsRoute, async (
            SubmitAiReportRequest request,
            ICurrentUser currentUser,
            AiSafetyReportHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.SubmitReportAsync(userId, request, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"{ReportsRoute}/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("SubmitAiSafetyReport")
        .WithTags(ApiTags.Ai)
        .Produces<AiReportDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }
}
