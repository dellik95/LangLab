using LangLab.Ai.Application.Retrieval;
using LangLab.Ai.Application.Workflows;
using LangLab.Ai.Contracts;
using LangLab.Api.Constants;
using LangLab.Api.Http;
using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Application.Authorization;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Contracts;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Api.Endpoints;

public static class AiRagWorkflowEndpoints
{
    public const string KnowledgeSearchRoute = "/api/ai/knowledge/search";
    public const string ExplainAndPracticeWorkflowRoute = "/api/ai/workflows/explain-and-practice";
    public const string AdminKnowledgeStatsRoute = "/api/admin/ai/knowledge/stats";
    public const string AdminKnowledgeReindexRoute = "/api/admin/ai/knowledge/reindex";

    public static IEndpointRouteBuilder MapAiRagWorkflowEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet(KnowledgeSearchRoute, async (
            string query,
            string? targetLanguage,
            int? topK,
            ICurrentUser currentUser,
            IEntitlementChecker entitlements,
            KnowledgeRetrievalService retrieval,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var hasPremium = (await entitlements.CheckAsync(userId, EntitlementKeys.CoursesAllLevels, ct)).IsAllowed;
            var hits = await retrieval.SearchAsync(query, targetLanguage ?? "es", hasPremium, topK ?? 5, ct);
            return Results.Ok(hits);
        })
        .RequireAuthorization()
        .WithName("SearchAiKnowledge")
        .WithTags(ApiTags.Ai);

        app.MapPost(ExplainAndPracticeWorkflowRoute, async (
            ExplainAndPracticeWorkflowRequest request,
            ICurrentUser currentUser,
            IEntitlementChecker entitlements,
            AgentWorkflowCoordinator coordinator,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (currentUser.UserId is not { } userId) return Results.Unauthorized();
            var hasPremium = (await entitlements.CheckAsync(userId, EntitlementKeys.CoursesAllLevels, ct)).IsAllowed;
            var outcome = await coordinator.ExecuteExplainAndPracticeAsync(
                userId,
                hasPremium,
                request,
                httpContext.TraceIdentifier,
                ct);
            return outcome.ToHttpResult(httpContext, Results.Ok);
        })
        .RequireAuthorization()
        .WithName("RunExplainAndPracticeWorkflow")
        .WithTags(ApiTags.Ai);

        app.MapGet(AdminKnowledgeStatsRoute, async (
            KnowledgeRetrievalService retrieval,
            CancellationToken ct) => Results.Ok(await retrieval.GetStatsAsync(ct)))
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAi);

        app.MapPost(AdminKnowledgeReindexRoute, async (
            ContentDbContext contentDb,
            IKnowledgeIndexSynchronizer synchronizer,
            CancellationToken ct) =>
        {
            var publishedCourses = await contentDb.Courses
                .AsNoTracking()
                .Include(c => c.Modules)
                    .ThenInclude(m => m.Lessons)
                .ToListAsync(ct);

            var indexedLessons = 0;
            var indexedChunks = 0;
            var archivedLessons = 0;

            foreach (var course in publishedCourses)
            {
                var visibility = course.LevelCode is "A1" or "A2" ? "Public" : "Premium";
                foreach (var lesson in course.Modules.SelectMany(m => m.Lessons))
                {
                    if (course.Status == PublicationStatus.Published && lesson.Status == PublicationStatus.Published)
                    {
                        var combined = string.Join("\n", new[] { lesson.Title, lesson.Summary, lesson.TheoryText, lesson.ExamplesText, lesson.ContentJson }
                            .Where(s => !string.IsNullOrWhiteSpace(s)));
                        var count = await synchronizer.UpsertLessonAsync(
                            new KnowledgeIndexDocument(
                                course.Id,
                                lesson.Id,
                                lesson.PublishedRevisionId,
                                course.TargetLanguage.Value,
                                course.InstructionLocale,
                                course.LevelCode,
                                visibility,
                                $"{course.Title}: {lesson.Title}",
                                combined),
                            ct);
                        indexedLessons++;
                        indexedChunks += count;
                    }
                    else
                    {
                        var removed = await synchronizer.ArchiveLessonAsync(lesson.Id, ct);
                        if (removed > 0) archivedLessons++;
                    }
                }
            }

            return Results.Ok(new { indexedLessons, indexedChunks, archivedLessons });
        })
        .RequireAuthorization(AuthorizationPolicies.AdminOnly)
        .WithTags(ApiTags.AdminAi);

        return app;
    }
}
