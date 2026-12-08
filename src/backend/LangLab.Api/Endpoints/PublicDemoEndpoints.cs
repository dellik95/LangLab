using System.Security.Cryptography;
using LangLab.Ai.Application.Translation;
using LangLab.Ai.Contracts;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.Ai.Application.Abstractions;
using LangLab.Api.Constants;
using LangLab.Api.Middleware;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Api.Endpoints;

public sealed record PublicDemoTranslateRequest(
    string Text,
    string SourceLanguage,
    string TargetLanguage,
    string InstructionLocale);

public sealed record PublicDemoTranslateResponse(
    string Translation,
    string Explanation,
    string SourceLanguage,
    string TargetLanguage);

public sealed record PublicDemoLessonDto(
    Guid LessonId,
    string CourseTitle,
    string LevelCode,
    string Title,
    string Summary,
    string TheoryText,
    string ExamplesText,
    string? ContentJson);

public sealed record PublicLanguageDemoResponse(
    string Code,
    string Slug,
    string NativeName,
    string DefaultVariant,
    string AccentColor,
    int PublishedCoursesCount,
    int PublishedLessonsCount,
    PublicDemoLessonDto? DemoLesson);

public static class PublicDemoEndpoints
{
    public const string LanguageDemoRoute = "/api/public/demo/languages/{code}";
    public const string GuestTranslateRoute = "/api/public/demo/translate";

    public static IEndpointRouteBuilder MapPublicDemoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(LanguageDemoRoute, async (
            string code,
            ContentDbContext contentDb,
            CancellationToken ct) =>
        {
            var normalized = NormalizeLanguageSlugOrCode(code);
            var language = await contentDb.Languages
                .AsNoTracking()
                .Where(l => l.IsEnabled)
                .ToListAsync(ct)
                .ContinueWith(
                    t => t.Result.FirstOrDefault(l =>
                        string.Equals(l.Code.Value, normalized, StringComparison.OrdinalIgnoreCase)),
                    ct);

            if (language is null)
            {
                return Results.NotFound(new { detail = $"Language '{code}' is not available." });
            }

            var langCode = language.Code;
            var langCourses = await contentDb.Courses
                .AsNoTracking()
                .Where(c => c.Status == PublicationStatus.Published && c.TargetLanguage == langCode)
                .OrderBy(c => c.LevelCode)
                .Select(c => new
                {
                    c.Id,
                    c.Slug,
                    c.Title,
                    c.LevelCode,
                    c.Summary,
                    PublishedLessonsCount = c.Modules
                        .Where(m => m.Status == PublicationStatus.Published)
                        .SelectMany(m => m.Lessons)
                        .Count(l => l.Status == PublicationStatus.Published)
                })
                .ToListAsync(ct);

            var baseLessonsQuery =
                from c in contentDb.Courses.AsNoTracking()
                where c.Status == PublicationStatus.Published && c.TargetLanguage == langCode
                from m in c.Modules
                where m.Status == PublicationStatus.Published
                from l in m.Lessons
                where l.Status == PublicationStatus.Published
                orderby c.LevelCode, m.Position, l.Position
                select new
                {
                    l.Id,
                    CourseTitle = c.Title,
                    c.LevelCode,
                    l.Title,
                    l.Summary,
                    l.TheoryText,
                    l.ExamplesText,
                    l.ContentJson,
                    l.IsDemoPreview
                };

            var picked = await baseLessonsQuery.FirstOrDefaultAsync(x => x.IsDemoPreview, ct)
                ?? await baseLessonsQuery.FirstOrDefaultAsync(x => x.ContentJson != null && x.ContentJson != "", ct)
                ?? await baseLessonsQuery.FirstOrDefaultAsync(ct);

            var demoLesson = picked is null
                ? null
                : new PublicDemoLessonDto(
                    picked.Id,
                    picked.CourseTitle,
                    picked.LevelCode,
                    picked.Title,
                    picked.Summary,
                    picked.TheoryText,
                    picked.ExamplesText,
                    picked.ContentJson);

            return Results.Ok(new PublicLanguageDemoResponse(
                Code: language.Code.Value,
                Slug: SlugForCode(language.Code.Value),
                NativeName: language.NativeName,
                DefaultVariant: language.DefaultVariant,
                AccentColor: language.AccentColor,
                PublishedCoursesCount: langCourses.Count,
                PublishedLessonsCount: langCourses.Sum(c => c.PublishedLessonsCount),
                DemoLesson: demoLesson));
        })
        .AllowAnonymous()
        .WithName("GetPublicLanguageDemo")
        .WithTags(ApiTags.PublicDemo);

        app.MapPost(GuestTranslateRoute, async (
            PublicDemoTranslateRequest request,
            ContextualTranslatorHandler translator,
            ICurrentUser user,
            HttpContext http,
            IAiContentModerator moderator,
            CancellationToken ct) =>
        {
            var text = request.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text) || text.Length > 180)
            {
                return Results.BadRequest(new { detail = "Guest translation text must be between 1 and 180 characters." });
            }

            var src = string.IsNullOrWhiteSpace(request.SourceLanguage) ? "uk" : request.SourceLanguage.Trim().ToLowerInvariant();
            var tgt = string.IsNullOrWhiteSpace(request.TargetLanguage) ? "es" : request.TargetLanguage.Trim().ToLowerInvariant();
            var locale = string.IsNullOrWhiteSpace(request.InstructionLocale) ? "uk" : request.InstructionLocale.Trim().ToLowerInvariant();

            var modDecision = await moderator.ModerateInputAsync(text, locale, ct);
            if (!modDecision.IsAllowed)
            {
                return Results.BadRequest(new { detail = modDecision.UserFriendlyMessage ?? "Input blocked by safety moderation." });
            }

            var owner = user.UserId ?? GuestOwner(http);
            var outcome = await translator.TranslateAsync(owner, new TranslateTextRequest(src, tgt, text, "A1",
                InstructionLocale: locale), ApiOutcomeMapper.ResolveTraceId(http), ct);
            http.Response.Headers.CacheControl = "private, no-store";
            return outcome.ToHttpResult(http, result => Results.Ok(new PublicDemoTranslateResponse(result.Translation,
                result.Explanation, result.SourceLanguage, result.TargetLanguage)));
        })
        .AllowAnonymous()
        .RequireRateLimiting(RateLimitPolicies.PublicDemo)
        .WithName("PublicDemoTranslate")
        .WithTags(ApiTags.PublicDemo);

        app.MapDelete(GuestTranslateRoute, async (HttpContext http, LangLab.Ai.Infrastructure.Persistence.AiDbContext db, CancellationToken ct) =>
        {
            if (http.Request.Cookies.ContainsKey(GuestCookie))
            {
                var owner = GuestOwner(http);
                await db.TranslationEntries.Where(x => x.UserId == owner).ExecuteDeleteAsync(ct);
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

    private static string NormalizeLanguageSlugOrCode(string raw) => raw.Trim().ToLowerInvariant() switch
    {
        "spanish" or "espanol" or "es" => "es",
        "german" or "deutsch" or "de" => "de",
        "french" or "francais" or "fr" => "fr",
        "english" or "en" => "en",
        var other => other
    };

    private static string SlugForCode(string code) => code.ToLowerInvariant() switch
    {
        "es" => "spanish",
        "de" => "german",
        "fr" => "french",
        "en" => "english",
        var other => other
    };
}
