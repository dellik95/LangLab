using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Progress;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;

namespace LangLab.Content.Tests;

internal sealed class InMemoryStudentProgressRepository(IReadOnlyList<PublishedLessonMeta> lessons)
    : IStudentProgressRepository
{
    public List<LessonProgress> Progresses { get; } = [];
    public List<LearningActivity> Activities { get; } = [];
    private IEnumerable<LearningActivity> StudyActivities => Activities.Where(a => a.Kind != LearningActivityKind.ProgressSaved);
    public List<XpTransaction> XpTransactions { get; } = [];
    public List<UserLanguageStats> Stats { get; } = [];

    public Task<PublishedLessonMeta?> FindPublishedLessonMetaAsync(Guid lessonId, CancellationToken cancellationToken = default) =>
        Task.FromResult(lessons.SingleOrDefault(l => l.LessonId == lessonId));

    public Task<IReadOnlyList<ProgressLesson>> GetProgressLessonsAsync(
        Guid userId, LanguageCode language, bool includeContent, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ProgressLesson>>(lessons
            .Where(l => l.TargetLanguage == language.Value)
            .Select(l =>
            {
                var saved = Progresses.SingleOrDefault(p => p.UserId == userId && p.LessonId == l.LessonId);
                return new ProgressLesson(includeContent ? l : l with { ContentJson = null }, saved?.IsCompleted ?? false,
                    saved?.ProgressPercent ?? 0, saved?.LastSectionId, saved?.UpdatedAtUtc);
            }).ToList());

    public Task<LessonProgress?> FindLessonProgressAsync(Guid userId, Guid lessonId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Progresses.SingleOrDefault(p => p.UserId == userId && p.LessonId == lessonId));

    public Task AddLessonProgressAsync(LessonProgress progress, CancellationToken cancellationToken = default)
    {
        Progresses.Add(progress);
        return Task.CompletedTask;
    }

    public Task<LearningActivity?> FindActivityAsync(Guid userId, string eventId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Activities.SingleOrDefault(a => a.UserId == userId && a.EventId == eventId));

    public Task AddActivityAsync(LearningActivity activity, CancellationToken cancellationToken = default)
    {
        Activities.Add(activity);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<ProgressDay>> GetProgressDaysAsync(
        Guid userId, LanguageCode language, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var days = new List<ProgressDay>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            var activity = StudyActivities.Where(a => a.UserId == userId && a.TargetLanguage == language && a.LocalDate == date).ToList();
            var xp = await GetDailyXpAsync(userId, language, date, ct);
            if (activity.Count > 0 || xp.Total != 0)
                days.Add(new ProgressDay(date, activity.Sum(a => a.DurationSec),
                    activity.Count(a => a.Kind == LearningActivityKind.LessonCompleted), activity.Count > 0, xp));
        }
        return days;
    }

    public Task<IReadOnlyList<LearningActivity>> GetRecentActivitiesAsync(
        Guid userId,
        LanguageCode targetLanguage,
        int limit,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<LearningActivity>>(
            StudyActivities
                .Where(a => a.UserId == userId && a.TargetLanguage == targetLanguage)
                .OrderByDescending(a => a.OccurredAtUtc)
                .Take(limit)
                .ToList());

    public Task<IReadOnlyList<DateOnly>> GetDistinctActivityLocalDatesInRangeAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly fromLocalDateInclusive,
        DateOnly toLocalDateInclusive,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DateOnly>>(
            StudyActivities
                .Where(a =>
                    a.UserId == userId &&
                    a.TargetLanguage == targetLanguage &&
                    a.Kind != LearningActivityKind.ProgressSaved &&
                    a.LocalDate >= fromLocalDateInclusive &&
                    a.LocalDate <= toLocalDateInclusive)
                .Select(a => a.LocalDate)
                .Distinct()
                .ToList());

    public Task<int?> GetAwardedXpAsync(Guid userId, string eventKey, CancellationToken cancellationToken = default) =>
        Task.FromResult(XpTransactions.SingleOrDefault(t => t.UserId == userId && t.EventKey == eventKey)?.Delta);

    public Task<IReadOnlySet<string>> GetExistingXpEventKeysAsync(
        Guid userId,
        IReadOnlyCollection<string> eventKeys,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlySet<string>>(
            XpTransactions
                .Where(t => t.UserId == userId && eventKeys.Contains(t.EventKey))
                .Select(t => t.EventKey)
                .ToHashSet(StringComparer.Ordinal));

    public Task<DailyXp> GetDailyXpAsync(Guid userId, LanguageCode language, DateOnly date, CancellationToken ct = default)
    {
        var day = XpTransactions.Where(t => t.UserId == userId && t.TargetLanguage == language && t.LocalDate == date).ToList();
        var bonus = day.Where(t => t.EventType == XpEventType.DailyGoalMet).Sum(t => t.Delta);
        return Task.FromResult(new DailyXp(day.Sum(t => t.Delta) - bonus, bonus));
    }

    public Task AddXpTransactionAsync(XpTransaction transaction, CancellationToken cancellationToken = default)
    {
        XpTransactions.Add(transaction);
        return Task.CompletedTask;
    }

    public Task<int> GetCompletedLessonsCountForLanguageAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default)
    {
        var langLessonIds = lessons
            .Where(l => string.Equals(l.TargetLanguage, targetLanguage.Value, StringComparison.OrdinalIgnoreCase))
            .Select(l => l.LessonId)
            .ToHashSet();
        return Task.FromResult(Progresses.Count(p => p.UserId == userId && p.IsCompleted && langLessonIds.Contains(p.LessonId)));
    }

    public Task<UserLanguageStats?> FindUserLanguageStatsAsync(Guid userId, LanguageCode targetLanguage, CancellationToken cancellationToken = default) =>
        Task.FromResult(Stats.SingleOrDefault(s => s.UserId == userId && s.TargetLanguage == targetLanguage));

    public Task AddUserLanguageStatsAsync(UserLanguageStats stats, CancellationToken cancellationToken = default)
    {
        Stats.Add(stats);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
