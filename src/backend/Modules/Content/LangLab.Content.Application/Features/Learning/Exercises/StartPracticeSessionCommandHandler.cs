using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using static LangLab.Content.Application.Features.Learning.Exercises.PracticeSessionMapping;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class StartPracticeSessionCommandHandler(
    IExerciseRepository repository,
    TimeProvider? timeProvider = null,
    IEntitlementChecker? entitlements = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<Outcome<ExerciseSessionDto>> HandleAsync(
        Guid userId,
        StartExerciseSessionRequest request,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var langCode = NormalizeLanguage(preferences.ActiveTargetLanguage);
        var targetLanguage = LanguageCode.FromTrusted(langCode);
        var desiredCount = Math.Clamp(request.Count ?? ExerciseLimits.DefaultSessionSize, 1, ExerciseLimits.MaxSessionSize);

        UserEntitlementSnapshot? userEntitlements = null;
        if (entitlements is not null)
        {
            userEntitlements = await entitlements.GetUserEntitlementsAsync(userId, cancellationToken);
            if (request.ExerciseType is { } requestedType && !IsExerciseTypeAllowed(requestedType, userEntitlements))
            {
                return (DomainFailure)new ForbiddenFailure(
                    EntitlementKeys.EntitlementRequiredErrorCode,
                    "This AI-graded practice mode requires a Pro subscription.");
            }
        }

        var candidates = await repository.GetPublishedExercisesAsync(
            targetLanguage,
            request.LessonId,
            request.CourseSlug,
            request.ExerciseType,
            request.LevelCode,
            cancellationToken);

        // If filtered by lessonId and empty, fallback to course/language pool so student is never stuck
        if (candidates.Count == 0 && request.LessonId.HasValue)
        {
            candidates = await repository.GetPublishedExercisesAsync(
                targetLanguage,
                lessonId: null,
                courseSlug: request.CourseSlug,
                type: request.ExerciseType,
                levelCode: request.LevelCode,
                cancellationToken: cancellationToken);
        }

        if (userEntitlements is not null)
        {
            candidates = candidates
                .Where(e => IsExerciseTypeAllowed(e.Type, userEntitlements))
                .ToArray();
        }

        if (candidates.Count == 0)
        {
            return (DomainFailure)new NotFoundFailure(
                ContentErrorCodes.SessionNoExercisesAvailable,
                "No published exercises are available for the selected filter.");
        }

        var selected = SelectBalancedExercises(candidates, desiredCount);
        var mode = !string.IsNullOrWhiteSpace(request.Mode)
            ? request.Mode.Trim().ToLowerInvariant()
            : request.ExerciseType?.ToString().ToLowerInvariant() ?? "mixed";

        var session = ExerciseSession.Create(
            userId,
            targetLanguage,
            mode,
            nowUtc,
            request.LessonId,
            request.CourseSlug);

        for (var i = 0; i < selected.Count; i++)
        {
            var ex = selected[i];
            var snapshot = BuildPromptSnapshotJson(ex);
            session.AddItem(
                ex.Id,
                ex.Version,
                ex.Type,
                ex.AccentPolicy,
                snapshot,
                ex.AnswerKeyJson,
                position: i + 1);
        }

        await repository.AddSessionAsync(session, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        return MapSessionDto(session);
    }

    private static IReadOnlyList<Exercise> SelectBalancedExercises(IReadOnlyList<Exercise> candidates, int count)
    {
        if (candidates.Count <= count)
        {
            return candidates;
        }

        // Round-robin across exercise types so mixed sessions feel varied & engaging
        var buckets = candidates
            .GroupBy(e => e.Type)
            .Select(g => new Queue<Exercise>(g.OrderBy(e => e.LevelCode).ThenBy(e => e.Id)))
            .ToList();

        var selected = new List<Exercise>(count);
        while (selected.Count < count && buckets.Count > 0)
        {
            for (var i = buckets.Count - 1; i >= 0 && selected.Count < count; i--)
            {
                if (buckets[i].Count > 0)
                {
                    selected.Add(buckets[i].Dequeue());
                }

                if (buckets[i].Count == 0)
                {
                    buckets.RemoveAt(i);
                }
            }
        }

        return selected;
    }
}
