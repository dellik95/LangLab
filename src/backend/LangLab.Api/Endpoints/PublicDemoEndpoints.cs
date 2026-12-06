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
                .FirstOrDefaultAsync(l => l.IsEnabled, ct);

            var allLanguages = await contentDb.Languages.AsNoTracking().Where(l => l.IsEnabled).ToListAsync(ct);
            language = allLanguages.FirstOrDefault(l =>
                string.Equals(l.Code.Value, normalized, StringComparison.OrdinalIgnoreCase));

            if (language is null)
            {
                return Results.NotFound(new { detail = $"Language '{code}' is not available." });
            }

            var courses = await contentDb.Courses
                .AsNoTracking()
                .Include(c => c.Modules)
                    .ThenInclude(m => m.Lessons)
                .Where(c => c.Status == PublicationStatus.Published)
                .ToListAsync(ct);

            var langCourses = courses
                .Where(c => string.Equals(c.TargetLanguage.Value, language.Code.Value, StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.LevelCode)
                .ToList();

            var publishedLessons = langCourses
                .SelectMany(c => c.Modules
                    .Where(m => m.Status == PublicationStatus.Published)
                    .OrderBy(m => m.Position)
                    .SelectMany(m => m.Lessons
                        .Where(l => l.Status == PublicationStatus.Published)
                        .OrderBy(l => l.Position)
                        .Select(l => (Course: c, Lesson: l))))
                .ToList();

            var demoPick = publishedLessons.FirstOrDefault(x => x.Lesson.IsDemoPreview)
                is { Lesson: not null } explicitDemo
                    ? explicitDemo
                    : publishedLessons.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.Lesson.ContentJson));

            if (demoPick.Lesson is null && publishedLessons.Count > 0)
            {
                demoPick = publishedLessons[0];
            }

            var demoLesson = demoPick.Lesson is null
                ? null
                : new PublicDemoLessonDto(
                    demoPick.Lesson.Id,
                    demoPick.Course.Title,
                    demoPick.Course.LevelCode,
                    demoPick.Lesson.Title,
                    demoPick.Lesson.Summary,
                    demoPick.Lesson.TheoryText,
                    demoPick.Lesson.ExamplesText,
                    demoPick.Lesson.ContentJson);

            return Results.Ok(new PublicLanguageDemoResponse(
                Code: language.Code.Value,
                Slug: SlugForCode(language.Code.Value),
                NativeName: language.NativeName,
                DefaultVariant: language.DefaultVariant,
                AccentColor: language.AccentColor,
                PublishedCoursesCount: langCourses.Count,
                PublishedLessonsCount: publishedLessons.Count,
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
