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
using LangLab.Identity.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Api.Endpoints;

public static partial class VocabularyEndpoints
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
        MapLearningPath(app);
        MapLexemes(app);
        MapDictionary(app);
        MapReviews(app);
        MapAdminLexemes(app);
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
