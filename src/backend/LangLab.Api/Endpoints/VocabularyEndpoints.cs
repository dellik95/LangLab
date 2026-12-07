using LangLab.Ai.Application.Translation;
using LangLab.Ai.Contracts;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Api.Speech;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Progress;
using LangLab.Content.Application.Vocabulary;
using LangLab.Identity.Contracts;
using Microsoft.Extensions.Caching.Memory;

namespace LangLab.Api.Endpoints;

public static class VocabularyEndpoints
{
    public const string EnrollmentsRoute = "/api/me/enrollments";
    public const string LearningPathRoute = "/api/me/learning-path";
    public const string CoursePathRoute = "/api/me/courses/{id:guid}/path";
    public const string LessonVocabularyRoute = "/api/lessons/{id:guid}/vocabulary";
    public const string CuratedLexemesRoute = "/api/lexemes";
    public const string LexemeLookupRoute = "/api/lexemes/lookup";

    public const string MyWordsRoute = "/api/me/words";
    public const string MyWordByIdRoute = "/api/me/words/{id:guid}";
    public const string ImportStarterWordsRoute = "/api/me/words/import-starter";

    public const string DueReviewsRoute = "/api/me/reviews/due";
    public const string RateReviewRoute = "/api/me/reviews/{id:guid}/rate";
    public const string CompleteReviewSessionRoute = "/api/me/reviews/complete-session";

    public const string AdminLexemesRoute = "/api/admin/lexemes";
    public const string AdminLessonLexemesRoute = "/api/admin/lessons/{id:guid}/lexemes";

    public static IEndpointRouteBuilder MapVocabularyEndpoints(this IEndpointRouteBuilder app)
    {
        // --- Learning Path & Enrollments (#21 [L02]) ---

        app.MapPost(EnrollmentsRoute, async (
            EnrollCourseRequest request,
            ICurrentUser currentUser,
            LearningPathHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.EnrollAsync(userId, request.CourseId, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("EnrollInCourse")
        .WithTags(ApiTags.LearningPath)
        .Produces<CourseEnrollmentDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(LearningPathRoute, async (
            string? language,
            string? courseSlug,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            LearningPathHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var dto = await handler.GetLearningPathAsync(userId, context.ActiveTargetLanguage, courseSlug, ct);
            return Results.Ok(dto);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyLearningPath")
        .WithTags(ApiTags.LearningPath)
        .Produces<LearningPathDto>(StatusCodes.Status200OK);

        app.MapGet(CoursePathRoute, async (
            Guid id,
            ICurrentUser currentUser,
            LearningPathHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.GetCoursePathAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyCoursePath")
        .WithTags(ApiTags.LearningPath)
        .Produces<LearningPathDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(LessonVocabularyRoute, async (
            Guid id,
            ICurrentUser currentUser,
            LearningPathHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var locale = ResolveLocale(httpContext);
            var outcome = await handler.GetLessonVocabularyAsync(id, currentUser.UserId, locale, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetLessonVocabulary")
        .WithTags(ApiTags.Vocabulary)
        .Produces<IReadOnlyList<LessonLexemeItemDto>>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(CuratedLexemesRoute, async (
            string? language,
            string? q,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            VocabularyHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var locale = ResolveLocale(httpContext);
            var list = await handler.GetCuratedLexemesAsync(userId, context.ActiveTargetLanguage, locale, q, ct);
            return Results.Ok(list);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetCuratedLexemes")
        .WithTags(ApiTags.Vocabulary)
        .Produces<IReadOnlyList<LessonLexemeItemDto>>(StatusCodes.Status200OK);

        // --- Tap-to-Translate & Save Instant Lexeme Lookup (#122 [UX01]) ---

        app.MapGet(LexemeLookupRoute, async (
            string? language,
            string? term,
            string? context,
            Guid? lessonId,
            string? locale,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            VocabularyHandler vocabHandler,
            ContextualTranslatorHandler aiTranslator,
            IMemoryCache memoryCache,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var cleanedTerm = (term ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(cleanedTerm) || cleanedTerm.Length > 160)
            {
                return Results.BadRequest(new { error = "A valid term (1-160 chars) is required." });
            }

            var userContext = await contextReader.GetAsync(userId, language, ct);
            var targetLang = userContext.ActiveTargetLanguage;
            var instructionLocale = !string.IsNullOrWhiteSpace(locale) && (locale.Equals("uk", StringComparison.OrdinalIgnoreCase) || locale.Equals("en", StringComparison.OrdinalIgnoreCase))
                ? locale.Trim().ToLowerInvariant()
                : ResolveLocale(httpContext);

            // 1. Instant local Lexeme / LessonLexeme / Personal Dictionary lookup (<100ms)
            var localHit = await vocabHandler.LookupLexemeAsync(
                userId,
                targetLang,
                cleanedTerm,
                instructionLocale,
                lessonId,
                context,
                ct);

            if (localHit is not null)
            {
                return Results.Ok(localHit);
            }

            // 2. Server cache check for prior AI contextual lookup
            var normalizedContextKey = (context ?? string.Empty).Trim();
            if (normalizedContextKey.Length > 140)
            {
                normalizedContextKey = normalizedContextKey[..140];
            }
            var cacheKey = $"lexeme-lookup:{targetLang}:{instructionLocale}:{cleanedTerm.ToLowerInvariant()}:{normalizedContextKey.ToLowerInvariant()}";

            if (memoryCache.TryGetValue<LexemeLookupDto>(cacheKey, out var cached) && cached is not null)
            {
                var savedId = await vocabHandler.FindSavedUserWordIdAsync(userId, targetLang, cleanedTerm, ct);
                return Results.Ok(cached with
                {
                    Source = "AiCached",
                    SavedUserWordId = savedId
                });
            }

            // 3. Contextual AI Translator fallback (#39) + 24h server cache
            var traceId = ApiOutcomeMapper.ResolveTraceId(httpContext);
            var aiOutcome = await aiTranslator.TranslateAsync(
                userId,
                new TranslateTextRequest(
                    SourceLanguage: targetLang,
                    TargetLanguage: instructionLocale,
                    Text: cleanedTerm,
                    LevelCode: "A1",
                    Context: string.IsNullOrWhiteSpace(context) ? null : context.Trim(),
                    InstructionLocale: instructionLocale,
                    RequestId: $"lookup-{targetLang}-{instructionLocale}-{cleanedTerm.ToLowerInvariant()}-{Guid.NewGuid():N}"),
                traceId,
                ct);

            if (aiOutcome.Value is TranslationResultDto aiResult)
            {
                var firstBreakdown = aiResult.GrammarBreakdown.FirstOrDefault();
                var isMultiWordPhrase = cleanedTerm.Contains(' ', StringComparison.Ordinal);
                var resolvedLemma = isMultiWordPhrase
                    ? cleanedTerm
                    : (!string.IsNullOrWhiteSpace(firstBreakdown?.Term) ? firstBreakdown.Term : cleanedTerm);
                var savedId = await vocabHandler.FindSavedUserWordIdAsync(userId, targetLang, resolvedLemma, ct);
                var dto = new LexemeLookupDto(
                    Term: cleanedTerm,
                    Lemma: resolvedLemma,
                    TargetLanguage: targetLang,
                    Translation: aiResult.Translation,
                    PartOfSpeech: isMultiWordPhrase ? "phrase" : "word",
                    LevelCode: aiResult.LevelCode,
                    PronunciationIpa: null,
                    GrammarNote: firstBreakdown?.GrammarNote ?? aiResult.Explanation,
                    ContextExample: !string.IsNullOrWhiteSpace(context) ? context.Trim() : aiResult.Examples.FirstOrDefault() ?? cleanedTerm,
                    Source: "AiLive",
                    LexemeId: null,
                    SavedUserWordId: savedId);

                memoryCache.Set(cacheKey, dto with { SavedUserWordId = null }, TimeSpan.FromHours(24));
                return Results.Ok(dto);
            }

            // Graceful fallback when AI quota is exhausted
            var fallbackSavedId = await vocabHandler.FindSavedUserWordIdAsync(userId, targetLang, cleanedTerm, ct);
            return Results.Ok(new LexemeLookupDto(
                Term: cleanedTerm,
                Lemma: cleanedTerm,
                TargetLanguage: targetLang,
                Translation: cleanedTerm,
                PartOfSpeech: cleanedTerm.Contains(' ', StringComparison.Ordinal) ? "phrase" : "word",
                LevelCode: "A1",
                PronunciationIpa: null,
                GrammarNote: null,
                ContextExample: !string.IsNullOrWhiteSpace(context) ? context.Trim() : cleanedTerm,
                Source: "Fallback",
                LexemeId: null,
                SavedUserWordId: fallbackSavedId));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.VocabTapTranslate)
        .WithName("LookupLexeme")
        .WithTags(ApiTags.Vocabulary)
        .Produces<LexemeLookupDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        // --- Personal Dictionary (#34 [V01]) ---

        app.MapGet(MyWordsRoute, async (
            string? language,
            string? q,
            string? topic,
            string? level,
            string? status,
            bool? favoritesOnly,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            VocabularyHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var response = await handler.GetDictionaryAsync(
                userId,
                context.ActiveTargetLanguage,
                q,
                topic,
                level,
                status,
                favoritesOnly ?? false,
                ct);
            return Results.Ok(response);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("GetMyDictionary")
        .WithTags(ApiTags.Vocabulary)
        .Produces<DictionaryResponseDto>(StatusCodes.Status200OK);

        app.MapPost(MyWordsRoute, async (
            SaveUserWordRequest request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            VocabularyHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, request.TargetLanguage, ct);
            var locale = ResolveLocale(httpContext);
            var outcome = await handler.SaveWordAsync(userId, request, context.ActiveTargetLanguage, locale, ct);
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/me/words/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("SaveUserWord")
        .WithTags(ApiTags.Vocabulary)
        .Produces<UserWordDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        app.MapPost(ImportStarterWordsRoute, async (
            string? language,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            VocabularyHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var locale = ResolveLocale(httpContext);
            var added = await handler.ImportStarterPackAsync(userId, context.ActiveTargetLanguage, locale, limit: 10, ct);
            return Results.Ok(new { added });
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("ImportStarterWords")
        .WithTags(ApiTags.Vocabulary);

        app.MapPatch(MyWordByIdRoute, async (
            Guid id,
            PatchUserWordRequest request,
            ICurrentUser currentUser,
            VocabularyHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.PatchWordAsync(userId, id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("PatchUserWord")
        .WithTags(ApiTags.Vocabulary)
        .Produces<UserWordDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapDelete(MyWordByIdRoute, async (
            Guid id,
            ICurrentUser currentUser,
            VocabularyHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.DeleteWordAsync(userId, id, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .WithName("DeleteUserWord")
        .WithTags(ApiTags.Vocabulary)
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // --- FSRS-5 Reviews (#35 [V02]) ---

        app.MapGet(DueReviewsRoute, async (
            string? language,
            int? limit,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            VocabularyHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, language, ct);
            var queue = await handler.GetDueReviewsAsync(userId, context.ActiveTargetLanguage, limit, ct);
            return Results.Ok(queue);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.SrsFlashcards)
        .WithName("GetDueReviews")
        .WithTags(ApiTags.Vocabulary)
        .Produces<DueReviewsQueueDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        app.MapPost(RateReviewRoute, async (
            Guid id,
            RateReviewCardRequest request,
            ICurrentUser currentUser,
            VocabularyHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var outcome = await handler.RateCardAsync(userId, id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.SrsFlashcards)
        .WithName("RateReviewCard")
        .WithTags(ApiTags.Vocabulary)
        .Produces<RateReviewCardResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPost(CompleteReviewSessionRoute, async (
            CompleteSrsSessionRequest request,
            ICurrentUser currentUser,
            IUserLearningContextReader contextReader,
            VocabularyHandler handler,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            var context = await contextReader.GetAsync(userId, targetLanguageOverride: null, ct);
            var prefs = new StudentLearningPreferences(context.Timezone, context.ActiveTargetLanguage, context.DailyMinutes);
            var result = await handler.CompleteSrsSessionAsync(userId, request, prefs, ct);
            return Results.Ok(result);
        })
        .RequireAuthorization(AuthorizationPolicies.AuthenticatedUser)
        .RequireEntitlement(EntitlementKeys.SrsFlashcards)
        .WithName("CompleteSrsReviewSession")
        .WithTags(ApiTags.Vocabulary)
        .Produces<CompleteSrsSessionResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden);

        // --- Admin Lexeme Management (#113 [L02a]) ---

        app.MapGet(AdminLexemesRoute, async (
            string? language,
            string? q,
            VocabularyHandler handler,
            CancellationToken ct) =>
        {
            var items = await handler.SearchAdminLexemesAsync(language ?? "es", q, ct);
            return Results.Ok(items);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("SearchAdminLexemes")
        .WithTags(ApiTags.AdminLexemes)
        .Produces<IReadOnlyList<AdminLexemeDto>>(StatusCodes.Status200OK);

        app.MapPost(AdminLexemesRoute, async (
            CreateAdminLexemeRequest request,
            VocabularyHandler handler,
            SpeechSynthesisService speechService,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.CreateAdminLexemeAsync(request, ct);
            if (outcome.Value is AdminLexemeDto created)
            {
                // Pre-cache TTS audio for newly created lexeme (zero-quota, content-hashed)
                await speechService.PrewarmTextsAsync([created.Lemma], cancellationToken: ct);
            }
            return outcome.ToHttpResult(httpContext, dto => Results.Created($"/api/admin/lexemes/{dto.Id}", dto));
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("CreateAdminLexeme")
        .WithTags(ApiTags.AdminLexemes)
        .Produces<AdminLexemeDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapGet(AdminLessonLexemesRoute, async (
            Guid id,
            VocabularyHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.GetAdminLessonLexemesAsync(id, ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("GetAdminLessonLexemes")
        .WithTags(ApiTags.AdminLexemes)
        .Produces<IReadOnlyList<LessonLexemeItemDto>>(StatusCodes.Status200OK);

        app.MapPut(AdminLessonLexemesRoute, async (
            Guid id,
            ReplaceLessonLexemesRequest request,
            VocabularyHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var outcome = await handler.ReplaceAdminLessonLexemesAsync(id, request, ct);
            return outcome.ToHttpResult(httpContext, Results.NoContent);
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithName("ReplaceAdminLessonLexemes")
        .WithTags(ApiTags.AdminLexemes)
        .Produces(StatusCodes.Status204NoContent);

        return app;
    }

    private static string ResolveLocale(HttpContext httpContext)
    {
        var header = httpContext.Request.Headers.AcceptLanguage.ToString();
        if (header.StartsWith("en", StringComparison.OrdinalIgnoreCase))
        {
            return "en";
        }

        return "uk";
    }
}
