using LangLab.Content.Application.Vocabulary.LearningPaths;
using LangLab.Content.Application.Vocabulary.Lexemes;
using LangLab.Content.Application.Vocabulary.Lookup;
using LangLab.Content.Application.Vocabulary.PersonalDictionary;
using LangLab.Content.Application.Vocabulary.Reviews;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.Content.Application.Speech;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Progress;
using LangLab.Content.Application.Vocabulary;
using LangLab.Identity.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;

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
            LexemeCatalogHandler handler,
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

        app.MapPost(LexemeLookupRoute, async (
            LookupRequest request,
            ICurrentUser currentUser,
            LexemeLookupHandler handler,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId)
            {
                return Results.Unauthorized();
            }

            httpContext.Response.Headers.CacheControl = "private, no-store";
            var outcome = await handler.LookupAsync(userId, request, ResolveLocale(httpContext), ApiOutcomeMapper.ResolveTraceId(httpContext), ct);
            if (outcome.Value is DomainFailure { Value: ValidationFailure { Code: LookupRequest.InvalidTermCode } invalid })
                return Results.BadRequest(new { error = invalid.Message });

            return outcome.ToHttpResult(httpContext, dto => Results.Ok(dto));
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
            PersonalDictionaryHandler handler,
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
            PersonalDictionaryHandler handler,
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
            PersonalDictionaryHandler handler,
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
            PersonalDictionaryHandler handler,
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
            PersonalDictionaryHandler handler,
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
            VocabularyReviewHandler handler,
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
            VocabularyReviewHandler handler,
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
            VocabularyReviewHandler handler,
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
            LexemeCatalogHandler handler,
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
            LexemeCatalogHandler handler,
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
            LexemeCatalogHandler handler,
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
            LexemeCatalogHandler handler,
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
