using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Application.Features.Learning.Gamification;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Repositories;

public sealed class GamificationRepository(ContentDbContext dbContext) : IGamificationRepository
{
    public async Task<UserGamificationMetrics> GetUserMetricsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly localDate,
        CancellationToken cancellationToken = default)
    {
        var stats = await dbContext.UserLanguageStats
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.UserId == userId && s.TargetLanguage == targetLanguage, cancellationToken);

        var completedLessons = await (
            from lp in dbContext.LessonProgresses.AsNoTracking()
            join l in dbContext.Lessons.AsNoTracking() on lp.LessonId equals l.Id
            join m in dbContext.Modules.AsNoTracking() on l.ModuleId equals m.Id
            join c in dbContext.Courses.AsNoTracking() on m.CourseId equals c.Id
            where lp.UserId == userId && lp.IsCompleted && c.TargetLanguage == targetLanguage
            select lp.Id).CountAsync(cancellationToken);

        var completedPractice = await dbContext.ExerciseSessions
            .AsNoTracking()
            .CountAsync(s => s.UserId == userId && s.TargetLanguage == targetLanguage && s.Status == ExerciseSessionStatus.Completed, cancellationToken);

        var perfectPractice = await dbContext.ExerciseSessions
            .AsNoTracking()
            .CountAsync(s => s.UserId == userId && s.TargetLanguage == targetLanguage && s.Status == ExerciseSessionStatus.Completed && s.ScorePercent >= 100, cancellationToken);

        var savedWords = await dbContext.UserWords
            .AsNoTracking()
            .CountAsync(w => w.UserId == userId && w.TargetLanguage == targetLanguage, cancellationToken);

        var todayXp = await dbContext.XpTransactions
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.TargetLanguage == targetLanguage && x.LocalDate == localDate)
            .SumAsync(x => (int?)x.Delta, cancellationToken) ?? 0;

        var todayLessons = await dbContext.LearningActivities
            .AsNoTracking()
            .CountAsync(a => a.UserId == userId && a.TargetLanguage == targetLanguage && a.LocalDate == localDate && a.Kind == LearningActivityKind.LessonCompleted, cancellationToken);

        var todayPractice = await dbContext.LearningActivities
            .AsNoTracking()
            .CountAsync(a => a.UserId == userId && a.TargetLanguage == targetLanguage && a.LocalDate == localDate && a.Kind == LearningActivityKind.PracticeCompleted, cancellationToken);

        var todayStartUtc = new DateTimeOffset(localDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var todayEndUtc = todayStartUtc.AddDays(1);
        var todaySrs = await dbContext.WordReviewEvents
            .AsNoTracking()
            .CountAsync(r => r.UserId == userId && r.ReviewedAtUtc >= todayStartUtc && r.ReviewedAtUtc < todayEndUtc, cancellationToken);

        return new UserGamificationMetrics(
            TotalXp: stats?.TotalXp ?? 0,
            CurrentStreak: stats?.CurrentStreak ?? 0,
            LongestStreak: stats?.LongestStreak ?? 0,
            CompletedLessons: completedLessons,
            CompletedPracticeSessions: completedPractice,
            PerfectPracticeSessions: perfectPractice,
            SavedWords: savedWords,
            TodayXp: todayXp,
            TodayLessons: todayLessons,
            TodayPracticeSessions: todayPractice,
            TodaySrsReviews: todaySrs);
    }

    public async Task<IReadOnlyList<AchievementDefinition>> GetActiveAchievementsAsync(CancellationToken cancellationToken = default) =>
        await dbContext.AchievementDefinitions
            .AsNoTracking()
            .Where(a => a.IsActive)
            .OrderBy(a => a.Position)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<UserAchievement>> GetUserAchievementsAsync(
        Guid userId,
        LanguageCode targetLanguage,
        CancellationToken cancellationToken = default) =>
        await dbContext.UserAchievements
            .Where(ua => ua.UserId == userId && ua.TargetLanguage == targetLanguage)
            .ToListAsync(cancellationToken);

    public async Task AddUserAchievementAsync(UserAchievement achievement, CancellationToken cancellationToken = default) =>
        await dbContext.UserAchievements.AddAsync(achievement, cancellationToken);

    public async Task<IReadOnlyList<DailyChallenge>> GetActiveDailyChallengesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.DailyChallenges
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Position)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<UserDailyChallenge>> GetUserDailyChallengesAsync(
        Guid userId,
        LanguageCode targetLanguage,
        DateOnly localDate,
        CancellationToken cancellationToken = default) =>
        await dbContext.UserDailyChallenges
            .Where(c => c.UserId == userId && c.TargetLanguage == targetLanguage && c.LocalDate == localDate)
            .ToListAsync(cancellationToken);

    public async Task AddUserDailyChallengeAsync(UserDailyChallenge challenge, CancellationToken cancellationToken = default) =>
        await dbContext.UserDailyChallenges.AddAsync(challenge, cancellationToken);

    public async Task<IReadOnlyList<RewardRuleVersion>> GetRewardRuleVersionsAsync(CancellationToken cancellationToken = default) =>
        await dbContext.RewardRuleVersions
            .OrderByDescending(v => v.Version)
            .ToListAsync(cancellationToken);

    public async Task AddRewardRuleVersionAsync(RewardRuleVersion version, CancellationToken cancellationToken = default) =>
        await dbContext.RewardRuleVersions.AddAsync(version, cancellationToken);

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.SaveChangesAsync(cancellationToken);
}
