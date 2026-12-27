using System.Security.Cryptography;
using LangLab.Translation.Application.Common;
using LangLab.Translation.Contracts;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Endpoints;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.Identity.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LangLab.Translation.Application.Features.Translation;

public sealed record PublicDemoTranslateResponse(
    string Translation,
    string Explanation,
    string SourceLanguage,
    string TargetLanguage);

public sealed class TranslationEndpoint : IEndpoint
{
    private const string GuestCookie = "langlab.demo.translation";
    private const int DefaultHistoryLimit = 20;
    private const int GuestTokenByteLength = 32;
    private const int GuestTokenHexLength = GuestTokenByteLength * 2;
    private const int GuestCookieLifetimeDays = 180;
    private const int GuidByteLength = 16;

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(string.Empty)
            .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
            .RequireAuthenticatedUser()
            .WithTags(ApiTags.Ai);

        group.MapPost(TranslationRoutes.TranslationsRoute, async (
            TranslateTextRequest request,
            IUserLearningContextReader contextReader,
            IContextualTranslator translator,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var userId = httpContext.GetRequiredUserId();
            httpContext.Response.Headers.CacheControl = HttpCacheHeaders.PrivateNoStore;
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
            var outcome = await translator.TranslateAsync(userId, effectiveRequest, traceId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireQuota(QuotaResourceKeys.TranslationCharacters)
        .WithName("CreateAiTranslation")
        .Produces<TranslationResultDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPost(TranslationRoutes.TranslationsRoute + "/batch", async (TranslateTextRequest[] inputs, IUserLearningContextReader context,
            ResolveTranslationBatchCommandHandler handler, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = HttpCacheHeaders.PrivateNoStore;
            if (!TranslateTextRequest.IsValidBatch(inputs)) return ApiOutcomeMapper.InvalidRequest(http, "Invalid translation batch.");
            var owner = http.GetRequiredUserId();
            if (inputs.Any(x => string.IsNullOrWhiteSpace(x.LevelCode)))
            {
                var learner = await context.GetAsync(owner, targetLanguageOverride: null, ct);
                inputs = inputs.Select(x => string.IsNullOrWhiteSpace(x.LevelCode) ? x with { LevelCode = learner.LevelCode } : x).ToArray();
            }
            var results = await handler.HandleAsync(owner, inputs, ApiOutcomeMapper.ResolveTraceId(http), ct);
            return Results.Ok(results.Select(x => x.Value is TranslationResultDto result
                ? new TranslationBatchItem(result, null)
                : new TranslationBatchItem(null, ((DomainFailure)x.Value!).GetCode())));
        })
        .RequireQuota(QuotaResourceKeys.TranslationCharacters)
        .WithName("BatchTranslate");

        group.MapGet(TranslationRoutes.MyTranslationsRoute, async (
            int? limit,
            GetTranslationHistoryQueryHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            httpContext.Response.Headers.CacheControl = HttpCacheHeaders.PrivateNoStore;
            var history = await handler.HandleAsync(httpContext.GetRequiredUserId(), limit ?? DefaultHistoryLimit, ct);
            return Results.Ok(history);
        })
        .WithName("GetMyTranslations")
        .Produces<IReadOnlyList<TranslationHistoryItemDto>>(StatusCodes.Status200OK);

        group.MapDelete(TranslationRoutes.MyTranslationByIdRoute, async (
            Guid id,
            DeleteHistoryItemCommandHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(httpContext.GetRequiredUserId(), id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .WithName("DeleteMyTranslation")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // Public guest demo translation endpoints
        app.MapPost(TranslationRoutes.GuestTranslateRoute, async (
            PublicDemoTranslateRequest request,
            GuestTranslation translator,
            ICurrentUser user,
            HttpContext http,
            CancellationToken ct) =>
        {
            var outcome = await translator.TranslateAsync(user.UserId ?? GuestOwner(http), request,
                ApiOutcomeMapper.ResolveTraceId(http), ct);
            http.Response.Headers.CacheControl = HttpCacheHeaders.PrivateNoStore;
            return outcome.ToHttpResult(http, result => Results.Ok(new PublicDemoTranslateResponse(result.Translation,
                result.Explanation, result.SourceLanguage, result.TargetLanguage)));
        })
        .AllowAnonymous()
        .RequireRateLimiting(RateLimitPolicies.PublicDemo)
        .WithName("PublicDemoTranslate")
        .WithTags(ApiTags.PublicDemo);

        app.MapDelete(TranslationRoutes.GuestTranslateRoute, async (HttpContext http, GuestTranslation translator, CancellationToken ct) =>
        {
            if (http.Request.Cookies.ContainsKey(GuestCookie))
            {
                var owner = GuestOwner(http);
                await translator.DeleteAsync(owner, ct);
                http.Response.Cookies.Delete(GuestCookie, new CookieOptions { Path = TranslationRoutes.GuestTranslateRoute });
            }
            return Results.NoContent();
        })
        .AllowAnonymous()
        .RequireRateLimiting(RateLimitPolicies.PublicDemo)
        .WithTags(ApiTags.PublicDemo);
    }

    private static Guid GuestOwner(HttpContext http)
    {
        if (!http.Request.Cookies.TryGetValue(GuestCookie, out var token) || token.Length != GuestTokenHexLength || !token.All(Uri.IsHexDigit))
        {
            token = Convert.ToHexString(RandomNumberGenerator.GetBytes(GuestTokenByteLength));
            http.Response.Cookies.Append(GuestCookie, token, new CookieOptions
            {
                HttpOnly = true, Secure = http.Request.IsHttps, SameSite = SameSiteMode.Strict, Path = TranslationRoutes.GuestTranslateRoute,
                MaxAge = TimeSpan.FromDays(GuestCookieLifetimeDays)
            });
        }
        return new Guid(SHA256.HashData(Convert.FromHexString(token)).AsSpan(0, GuidByteLength));
    }
}
