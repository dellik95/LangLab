using LangLab.BuildingBlocks.Presentation.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using LangLab.Content.Application.Features.Learning.Vocabulary.LearningPaths;
using LangLab.Content.Application.Features.Learning.Vocabulary.Lexemes;
using LangLab.Content.Application.Features.Learning.Vocabulary.Lookup;
using LangLab.Content.Application.Features.Learning.Vocabulary.PersonalDictionary;
using LangLab.Content.Application.Features.Learning.Vocabulary.Reviews;
using LangLab.BuildingBlocks.Presentation.Constants;
using LangLab.BuildingBlocks.Presentation.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Identity.Contracts;
using LangLab.BuildingBlocks.Domain.Outcomes;

namespace LangLab.Content.Application.Features.Learning.Vocabulary;

public sealed partial class VocabularyEndpoints : IEndpoint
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

    public void MapEndpoint(IEndpointRouteBuilder app) => MapVocabularyEndpoints(app);

    private static IEndpointRouteBuilder MapVocabularyEndpoints(IEndpointRouteBuilder app)
    {
        MapLearningPath(app);
        MapLexemes(app);
        MapDictionary(app);
        MapDecks(app);
        MapReviews(app);
        MapAdminLexemes(app);
        return app;
    }
}

