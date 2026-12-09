using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Retention;

public sealed class ContentDataRetentionHandler(ContentDbContext dbContext) : IDataRetentionHandler
{
    public string ModuleName => "Content";

    public Task<DataPurgeResult> PurgeExpiredDataAsync(
        DataRetentionPolicyOptions policy,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        // Active learning progress, dictionary, and mastered stats are retained while the account exists.
        return Task.FromResult(new DataPurgeResult(ModuleName, 0, 0));
    }

    public async Task<UserDataExportSection> ExportUserDataAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var enrollments = await dbContext.CourseEnrollments
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .Select(e => new { e.Id, e.CourseId, e.StartedAtUtc })
            .ToListAsync(cancellationToken);

        var stats = await dbContext.UserLanguageStats
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => new
            {
                targetLanguage = s.TargetLanguage.Value,
                s.TotalXp,
                s.CurrentStreak,
                s.LongestStreak,
                s.StreakFreezes
            })
            .ToListAsync(cancellationToken);

        var lessonProgress = await dbContext.LessonProgresses
            .AsNoTracking()
            .Where(lp => lp.UserId == userId)
            .Select(lp => new
            {
                lp.LessonId,
                lp.ProgressPercent,
                lp.IsCompleted,
                lp.CompletedAtUtc,
                lp.UpdatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var words = await dbContext.UserWords
            .AsNoTracking()
            .Include(w => w.ReviewState)
            .Where(w => w.UserId == userId)
            .Select(w => new
            {
                w.Id,
                targetLanguage = w.TargetLanguage.Value,
                w.Lemma,
                w.Translation,
                w.Example,
                w.Topic,
                w.LevelCode,
                w.PartOfSpeech,
                sourceType = w.SourceType.ToString(),
                w.IsFavorite,
                srsState = w.ReviewState == null ? "New" : w.ReviewState.State.ToString(),
                dueAtUtc = w.ReviewState == null ? (DateTimeOffset?)null : w.ReviewState.DueAtUtc,
                w.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var mistakes = await dbContext.UserMistakes
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .Select(m => new
            {
                targetLanguage = m.TargetLanguage.Value,
                sourceType = m.SourceType.ToString(),
                m.PromptPreview,
                m.ExpectedAnswer,
                m.WrongCount,
                m.ConsecutiveCorrectCount,
                m.LastMistakeAtUtc,
                m.MasteredAtUtc
            })
            .ToListAsync(cancellationToken);

        var sessions = await dbContext.ExerciseSessions
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => new
            {
                s.Id,
                targetLanguage = s.TargetLanguage.Value,
                s.Mode,
                status = s.Status.ToString(),
                s.TotalItems,
                s.ScorePercent,
                s.XpAwarded,
                s.StartedAtUtc,
                s.CompletedAtUtc
            })
            .ToListAsync(cancellationToken);

        return new UserDataExportSection(ModuleName, new
        {
            enrollments,
            languageStats = stats,
            lessonProgress,
            personalDictionary = words,
            mistakes,
            practiceSessions = sessions
        });
    }

    public async Task<UserDeletionResult> DeleteOrAnonymizeUserDataAsync(
        Guid requestId,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var receipt = await dbContext.Set<DeletionReceipt>().FindAsync([requestId], cancellationToken);
        if (receipt is not null)
            return new UserDeletionResult(ModuleName, receipt.RecordsDeleted, receipt.RecordsAnonymized);

        var deleted = 0;

        var wordReviews = await dbContext.WordReviewEvents.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (wordReviews.Count > 0) { dbContext.WordReviewEvents.RemoveRange(wordReviews); deleted += wordReviews.Count; }

        var words = await dbContext.UserWords.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (words.Count > 0) { dbContext.UserWords.RemoveRange(words); deleted += words.Count; }

        var mistakes = await dbContext.UserMistakes.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (mistakes.Count > 0) { dbContext.UserMistakes.RemoveRange(mistakes); deleted += mistakes.Count; }

        var sessions = await dbContext.ExerciseSessions.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (sessions.Count > 0) { dbContext.ExerciseSessions.RemoveRange(sessions); deleted += sessions.Count; }

        var activities = await dbContext.LearningActivities.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (activities.Count > 0) { dbContext.LearningActivities.RemoveRange(activities); deleted += activities.Count; }

        var xp = await dbContext.XpTransactions.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (xp.Count > 0) { dbContext.XpTransactions.RemoveRange(xp); deleted += xp.Count; }

        var progress = await dbContext.LessonProgresses.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (progress.Count > 0) { dbContext.LessonProgresses.RemoveRange(progress); deleted += progress.Count; }

        var enrollments = await dbContext.CourseEnrollments.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (enrollments.Count > 0) { dbContext.CourseEnrollments.RemoveRange(enrollments); deleted += enrollments.Count; }

        var stats = await dbContext.UserLanguageStats.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (stats.Count > 0) { dbContext.UserLanguageStats.RemoveRange(stats); deleted += stats.Count; }

        dbContext.Add(new DeletionReceipt(requestId, deleted, 0));
        await dbContext.SaveChangesAsync(cancellationToken);
        return new UserDeletionResult(ModuleName, deleted, 0);
    }
}
