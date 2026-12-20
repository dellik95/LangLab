using System.Security.Cryptography;
using LangLab.Ai.Application.Translation;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Api.Middleware;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Content.Contracts;

namespace LangLab.Api.Endpoints;

public sealed record PublicDemoTranslateResponse(
    string Translation,
    string Explanation,
    string SourceLanguage,
    string TargetLanguage);

public static class PublicDemoEndpoints
{
    public const string LanguageDemoRoute = "/api/public/demo/languages/{code}";
    public const string GuestTranslateRoute = "/api/public/demo/translate";

    public static IEndpointRouteBuilder MapPublicDemoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(LanguageDemoRoute, async (
            string code,
            IPublicDemoReader catalog,
            CancellationToken ct) =>
        {
            var demo = await catalog.GetDemoAsync(code, ct);
            return demo is null ? Results.NotFound(new { detail = $"Language '{code}' is not available." }) : Results.Ok(demo);
        })
        .AllowAnonymous()
        .WithName("GetPublicLanguageDemo")
        .WithTags(ApiTags.PublicDemo);

        app.MapPost(GuestTranslateRoute, async (
            PublicDemoTranslateRequest request,
            GuestTranslation translator,
            ICurrentUser user,
            HttpContext http,
            CancellationToken ct) =>
        {
            var outcome = await translator.TranslateAsync(user.UserId ?? GuestOwner(http), request,
                ApiOutcomeMapper.ResolveTraceId(http), ct);
            http.Response.Headers.CacheControl = "private, no-store";
            return outcome.ToHttpResult(http, result => Results.Ok(new PublicDemoTranslateResponse(result.Translation,
                result.Explanation, result.SourceLanguage, result.TargetLanguage)));
        })
        .AllowAnonymous()
        .RequireRateLimiting(RateLimitPolicies.PublicDemo)
        .WithName("PublicDemoTranslate")
        .WithTags(ApiTags.PublicDemo);

        app.MapDelete(GuestTranslateRoute, async (HttpContext http, GuestTranslation translator, CancellationToken ct) =>
        {
            if (http.Request.Cookies.ContainsKey(GuestCookie))
            {
                var owner = GuestOwner(http);
                await translator.DeleteAsync(owner, ct);
                http.Response.Cookies.Delete(GuestCookie, new CookieOptions { Path = GuestTranslateRoute });
            }
            return Results.NoContent();
        }).AllowAnonymous().RequireRateLimiting(RateLimitPolicies.PublicDemo).WithTags(ApiTags.PublicDemo);

        return app;
    }

    // Only the browser holds the random capability. Database and audit IDs cannot be replayed as cookies.
    private const string GuestCookie = "langlab.demo.translation";

    private static Guid GuestOwner(HttpContext http)
    {
        if (!http.Request.Cookies.TryGetValue(GuestCookie, out var token) || token.Length != 64 || !token.All(Uri.IsHexDigit))
        {
            token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            http.Response.Cookies.Append(GuestCookie, token, new CookieOptions
            {
                HttpOnly = true, Secure = http.Request.IsHttps, SameSite = SameSiteMode.Strict, Path = GuestTranslateRoute,
                MaxAge = TimeSpan.FromDays(180)
            });
        }
        return new Guid(SHA256.HashData(Convert.FromHexString(token)).AsSpan(0, 16));
    }

}
