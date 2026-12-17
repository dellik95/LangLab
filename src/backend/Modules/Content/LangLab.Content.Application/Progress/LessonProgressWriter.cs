using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using LangLab.BuildingBlocks.Domain.Outcomes;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Identity.Contracts;
using static LangLab.Content.Application.Progress.RewardProjections;
using static LangLab.Content.Application.Progress.StudentRewards;

namespace LangLab.Content.Application.Progress;

public sealed record LessonChange(
    Guid LessonId, int? Percent, bool Complete, int Duration, string? Section, string? State,
    string? EventId, bool Reset = false, DateTimeOffset? OccurredAtUtc = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ExpectedGeneration = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? ExpectedLessonVersion = null);

public sealed record LessonWriteResult(
    LessonProgress Progress, LessonPositionResultDto Position, LessonCompletionResultDto Completion);

public sealed class LessonProgressWriter(
    IStudentProgressRepository repository,
    StudentRewards rewards,
    IUserLearningContextReader contextReader)
{
    private static readonly TimeSpan AllowedClockSkew = TimeSpan.FromMinutes(2);

    public async Task<Outcome<LessonWriteResult>> SaveAsync(
        Guid userId, LessonChange change, CancellationToken ct)
    {
        for (var attempt = 0; attempt < ContentLimits.ProgressWriteAttempts; attempt++)
        {
            var result = await StageAsync(userId, change, ct);
            if (result.Value is DomainFailure || await repository.TrySaveProgressAsync(ct))
            {
                return result;
            }
        }

        return (DomainFailure)new ConflictFailure(ContentErrorCodes.ProgressConcurrent, "Progress changed. Retry with the same event id.");
    }

    // Offline sync adds its receipt to this unit of work before committing.
    public async Task<Outcome<LessonWriteResult>> StageAsync(
        Guid userId, LessonChange change, CancellationToken ct, bool offline = false)
    {
        if (change.State?.Length > ContentLimits.MaxProgressStateJsonLength ||
            change.Section?.Length > ContentLimits.LastSectionIdMaxLength ||
            change.EventId?.Length > ContentLimits.EventIdMaxLength)
        {
            return (DomainFailure)ValidationFailure.ForField("progress", "Progress field exceeds its maximum length.");
        }

        var lessonId = change.LessonId;
        var meta = await repository.FindPublishedLessonMetaAsync(lessonId, ct);
        if (meta is null)
        {
            return (DomainFailure)new NotFoundFailure(ContentErrorCodes.LessonNotFound, "Lesson not found.");
        }

        var now = rewards._timeProvider.GetUtcNow();
        // Offline actions can arrive after the learner has switched languages.
        var preferences = await contextReader.GetAsync(userId, meta.TargetLanguage, ct);
        var zone = NormalizeTimezone(preferences.Timezone);
        var day = StreakCalculator.ToLocalDate(now, zone);
        var language = LanguageCode.FromTrusted(meta.TargetLanguage);
        var goal = NormalizeDailyGoal(preferences.DailyMinutes);
        var seconds = Math.Clamp(change.Duration, 0, ContentLimits.MaxActiveIntervalSeconds);
        var complete = change.Complete || change.Percent >= ContentLimits.MaxProgressPercent;
        var eventId = NormalizeEventId(change.EventId);
        var hash = eventId is null ? null : Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(change)));
        var prior = eventId is null ? null : await repository.FindActivityAsync(userId, eventId, ct);
        var progress = await repository.FindLessonProgressAsync(userId, lessonId, ct);
        if (prior is not null && (prior.LessonId != lessonId || progress is null ||
            (prior.PayloadHash is null ? prior.DurationSec != seconds : prior.PayloadHash != hash)))
        {
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.ProgressEventReused, "Event id already used for a different action.");
        }

        if (prior is null && change.ExpectedLessonVersion is { } version && version != meta.LessonVersion)
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.ProgressStale, "The lesson changed. Reload the lesson.");

        var generation = progress?.TrainerGeneration ?? Guid.Empty;
        if (prior is null && ((offline && change.ExpectedGeneration is null && generation != Guid.Empty) ||
            change.ExpectedGeneration is { } expected && (expected != generation ||
             change.Reset && (!Guid.TryParseExact(eventId, "D", out var next) || next == Guid.Empty || next == expected))))
        {
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.ProgressStale, "The trainer was reset. Reload the lesson.");
        }

        if (prior is null && change.OccurredAtUtc is { } timestamp &&
            (timestamp > now + AllowedClockSkew || timestamp <= (progress?.LastActionAtUtc ?? progress?.UpdatedAtUtc)))
        {
            return (DomainFailure)new ConflictFailure(ContentErrorCodes.ProgressStale, "Action is stale or dated in the future.");
        }

        // An older client can repeat a completion without an action key. A new
        // study interval on a completed lesson must carry its own key or timestamp.
        var repeatedCompletion = eventId is null && change.OccurredAtUtc is null &&
            complete && !change.Reset && progress?.IsCompleted == true;
        if (repeatedCompletion) seconds = 0;
        var apply = prior is null && (!repeatedCompletion ||
            !string.IsNullOrWhiteSpace(change.State) && change.State != progress?.StateJson ||
            !string.IsNullOrWhiteSpace(change.Section) && change.Section.Trim() != progress?.LastSectionId);
        var newlyCompleted = false;
        if (apply)
        {
            if (progress is null)
            {
                progress = LessonProgress.Create(userId, lessonId, change.Percent ?? 0, complete,
                    change.State ?? "{}", now, change.Section, seconds);
                await repository.AddLessonProgressAsync(progress, ct);
                newlyCompleted = complete;
            }
            else
            {
                newlyCompleted = progress.Update(change.Percent ?? progress.ProgressPercent, complete,
                    change.State ?? string.Empty, now, change.Section, seconds, change.Reset);
            }

            progress.RecordActionTime(change.OccurredAtUtc ?? now, change.Reset, eventId);
        }

        var stats = await repository.FindUserLanguageStatsAsync(userId, language, ct);
        var today = await repository.GetStudySecondsOnLocalDateAsync(userId, language, day, ct);
        var xp = 0;
        var bonus = 0;
        if (apply && (complete || seconds > 0 || eventId is not null))
        {
            var xpKey = $"lesson-complete:{lessonId:D}";
            var first = complete && !await repository.HasXpTransactionAsync(userId, xpKey, ct);
            if (first || seconds > 0 || eventId is not null)
            {
                var kind = first ? LearningActivityKind.LessonCompleted : LearningActivityKind.LessonStudy;
                await repository.AddActivityAsync(LearningActivity.Create(userId, lessonId, language, kind,
                    now, day, zone, seconds, eventId ?? $"lesson:{Guid.CreateVersion7():N}", hash), ct);
            }

            if (first || seconds > 0)
            {
                if (stats is null)
                {
                    stats = UserLanguageStats.Create(userId, language, now);
                    await repository.AddUserLanguageStatsAsync(stats, ct);
                }

                if (first)
                {
                    xp = XpRulesV1.LessonCompletedXp;
                    await repository.AddXpTransactionAsync(XpTransaction.Create(userId, language,
                        XpEventType.LessonCompleted, xp, xpKey, day, zone, now), ct);
                    stats.ApplyXp(xp, now);
                    stats.IncrementCompletedLessons(now);
                }

                today += seconds;
                stats.RecordStudyDuration(seconds, now);
                var activeDays = await rewards.GetDistinctActiveDaysIncludingAsync(userId, language, day, ct);
                stats.ApplyStreakUpdate(day, activeDays, now);
                bonus = await rewards.TryAwardDailyGoalAsync(userId, lessonId, language, day, zone,
                    today, goal, stats, now, ct);
            }
        }

        var streak = stats is null ? 0 : StreakCalculator.ComputeEffectiveStreak(
            stats.LastActivityLocalDate, stats.CurrentStreak, stats.StreakFreezes, day);
        var position = new LessonPositionResultDto(lessonId, progress!.ProgressPercent, progress.IsCompleted,
            progress.LastSectionId, progress.ActiveDurationSec, today / SecondsPerMinute, today >= goal * SecondsPerMinute, bonus, progress.UpdatedAtUtc);
        var completion = new LessonCompletionResultDto(lessonId, progress.ProgressPercent, progress.IsCompleted,
            newlyCompleted || xp > 0, xp, bonus, stats?.TotalXp ?? 0, streak, stats?.LongestStreak ?? 0,
            stats?.StreakFreezes ?? 0, progress.UpdatedAtUtc, progress.CompletedAtUtc);
        return new LessonWriteResult(progress, position, completion);
    }
}
