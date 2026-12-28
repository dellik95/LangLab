using LangLab.BuildingBlocks.Application.Abstractions;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Enums;
using static LangLab.Content.Application.Features.Learning.Exercises.PracticeSessionMapping;

namespace LangLab.Content.Application.Features.Learning.Exercises;

public sealed class RefreshPracticeOverviewCommandHandler(
    IExerciseRepository repository,
    TimeProvider? timeProvider = null,
    IEntitlementChecker? entitlements = null)
{
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<PracticeOverviewDto> HandleAsync(
        Guid userId,
        StudentLearningPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();
        var langCode = NormalizeLanguage(preferences.ActiveTargetLanguage);
        var targetLanguage = LanguageCode.FromTrusted(langCode);

        var userEntitlements = entitlements is not null
            ? await entitlements.GetUserEntitlementsAsync(userId, cancellationToken)
            : null;
        var published = (await repository.GetPublishedExercisesAsync(targetLanguage, cancellationToken: cancellationToken))
            .Where(e => IsExerciseTypeAllowed(e.Type, userEntitlements))
            .ToArray();
        var recentSessions = await repository.GetUserSessionsAsync(userId, targetLanguage, limit: 12, cancellationToken);

        var abandonedAny = false;
        foreach (var s in recentSessions)
        {
            var prevStatus = s.Status;
            s.MarkAbandonedIfExpired(nowUtc);
            if (s.Status != prevStatus)
            {
                abandonedAny = true;
            }
        }

        if (abandonedAny)
        {
            await repository.SaveChangesAsync(cancellationToken);
        }

        var completedThisWeek = await repository.GetCompletedSessionsCountSinceAsync(
            userId,
            targetLanguage,
            nowUtc.AddDays(-7),
            cancellationToken);

        var weeklyGoal = ExerciseLimits.WeeklyPracticeGoalSessions;
        var weeklyPercent = Math.Min(100, (int)Math.Round((completedThisWeek * 100.0) / weeklyGoal, MidpointRounding.AwayFromZero));

        var activeSession = recentSessions.FirstOrDefault(s => s.Status == ExerciseSessionStatus.InProgress);
        var activeAnswered = activeSession?.Items.Count(i => i.IsAnswered) ?? 0;

        var modeList = new List<PracticeModeSummaryDto>
        {
            new(
                "mixed",
                null,
                published.Length,
                published.Select(e => e.LevelCode).Distinct().OrderBy(l => l).ToArray())
        };

        foreach (var type in Enum.GetValues<ExerciseType>())
        {
            if (!IsExerciseTypeAllowed(type, userEntitlements))
            {
                continue;
            }

            var matching = published.Where(e => e.Type == type).ToArray();
            modeList.Add(new PracticeModeSummaryDto(
                type.ToString().ToLowerInvariant(),
                type,
                matching.Length,
                matching.Select(e => e.LevelCode).Distinct().OrderBy(l => l).ToArray()));
        }

        var recentDtos = recentSessions
            .Take(8)
            .Select(s => new RecentPracticeSessionDto(
                s.Id,
                s.Mode,
                s.Status,
                s.TotalItems,
                s.CorrectItems,
                s.ScorePercent,
                s.XpAwarded,
                s.Items.Count(i => i.IsAnswered && !i.IsCorrect),
                s.StartedAtUtc,
                s.CompletedAtUtc))
            .ToArray();

        return new PracticeOverviewDto(
            targetLanguage.Value,
            published.Length,
            completedThisWeek,
            weeklyGoal,
            weeklyPercent,
            activeSession?.Id,
            activeAnswered,
            activeSession?.TotalItems ?? 0,
            modeList,
            recentDtos);
    }
}
