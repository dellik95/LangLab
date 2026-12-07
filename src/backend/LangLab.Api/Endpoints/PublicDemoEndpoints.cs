using System.Text.Json;
using LangLab.Ai.Application.Abstractions;
using LangLab.Ai.Application.Prompts;
using LangLab.Ai.Application.Safety;
using LangLab.Ai.Domain.Constants;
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
            IAiChatProvider aiProvider,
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

            try
            {
                var systemPrompt = PromptInjectionGuard.BuildIsolatedSystemPrompt(
                    $"You are LangLab guest demo translator. Translate from {src} to {tgt}. Write a 1-sentence explanation strictly in {locale}. Return JSON with keys: translation, explanation.");
                var userPrompt = PromptInjectionGuard.WrapUntrustedUserInput(
                    "Guest demo phrase",
                    text,
                    $"Direction: {src} -> {tgt}\nInstruction locale for all explanations: {locale}");

                var aiResponse = await aiProvider.CompleteStructuredAsync<JsonElement>(
                    new AiProviderRequest(
                        AiAgentKeys.Translator,
                        "gpt-4.1-nano",
                        systemPrompt,
                        userPrompt,
                        $"guest-{Guid.NewGuid():N}"[..16],
                        locale,
                        [],
                        0.2f,
                        250,
                        RequireJsonObject: true),
                    ct);

                using var doc = JsonDocument.Parse(aiResponse.RawContent);
                var root = doc.RootElement;
                if (root.TryGetProperty("data", out var inner) && inner.ValueKind == JsonValueKind.Object)
                {
                    root = inner;
                }

                var translation = root.TryGetProperty("translation", out var tr) ? tr.GetString() ?? text : text;
                var explanation = root.TryGetProperty("explanation", out var ex) ? ex.GetString() ?? string.Empty : string.Empty;

                return Results.Ok(new PublicDemoTranslateResponse(translation, explanation, src, tgt));
            }
            catch
            {
                var fallbackExplanation = locale == "uk"
                    ? "Створіть безкоштовний акаунт LangLab для повного AI-розбору граматики та контекстних прикладів."
                    : "Create a free LangLab account for full AI grammar breakdowns and contextual examples.";
                return Results.Ok(new PublicDemoTranslateResponse($"[{tgt.ToUpperInvariant()}] {text}", fallbackExplanation, src, tgt));
            }
        })
        .AllowAnonymous()
        .RequireRateLimiting(RateLimitPolicies.PublicDemo)
        .WithName("PublicDemoTranslate")
        .WithTags(ApiTags.PublicDemo);

        return app;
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
