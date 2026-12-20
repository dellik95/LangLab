using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Contracts;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Retention;

public sealed class ContentDataRetentionHandler(ContentDbContext dbContext, ICommunityProfileReader? profiles = null) : IDataRetentionHandler
{
    public static async Task<bool?> HasDeletionReceiptAsync(ContentDbContext db, Guid id, CancellationToken ct)
    {
        if (!await db.ProcessedMessages.AnyAsync(p => p.MessageId == id && p.HandlerName == DeletionCoverage, ct))
            return false;
        return await db.Set<DeletionReceipt>().AnyAsync(r => r.Id == id, ct) ? true : null;
    }


    public const string DeletionCoverage = "content.user-deletion.v2";
    public string ModuleName => "Content";

    public async Task<DataPurgeResult> PurgeExpiredDataAsync(
        DataRetentionPolicyOptions policy,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        // Active learning progress, dictionary, and mastered stats are retained while the account exists.
        var expired = await GenerationWork.PurgeExpiredAsync(dbContext, nowUtc, policy.BatchSize, cancellationToken);
        return new DataPurgeResult(ModuleName, expired, 0);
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
            practiceSessions = sessions,
            teamMemberships = await dbContext.TeamMembers.AsNoTracking().Where(x => x.UserId == userId)
                .Select(x => new { x.TeamId, x.DisplayName, x.Email, x.Role, x.JoinedAtUtc, x.RemovedAtUtc }).ToListAsync(cancellationToken),
            leaderboard = await dbContext.LeaderboardOptIns.AsNoTracking().Where(x => x.UserId == userId)
                .Select(x => new { x.TargetLanguage, x.PublicAlias, x.IsOptedIn }).ToListAsync(cancellationToken),
            offlineActions = await dbContext.OfflineSyncEvents.AsNoTracking().Where(x => x.UserId == userId)
                .Select(x => new { x.LessonId, x.Kind, x.Status, x.ProcessedAtUtc }).ToListAsync(cancellationToken),
            achievements = await dbContext.UserAchievements.AsNoTracking().Where(x => x.UserId == userId)
                .Select(x => new { x.AchievementId, x.ProgressValue, x.UnlockedAtUtc }).ToListAsync(cancellationToken),
            challenges = await dbContext.UserDailyChallenges.AsNoTracking().Where(x => x.UserId == userId)
                .Select(x => new { x.ChallengeId, x.LocalDate, x.ProgressValue, x.CompletedAtUtc }).ToListAsync(cancellationToken),
            placement = await dbContext.PlacementAttempts.AsNoTracking().Where(x => x.UserId == userId)
                .Select(x => new { x.Id, x.StartedAtUtc, x.CompletedAtUtc, x.RecommendedLevel, x.ScorePercent }).ToListAsync(cancellationToken),
            placementAnswers = await dbContext.PlacementAnswers.AsNoTracking()
                .Where(x => dbContext.PlacementAttempts.Any(p => p.Id == x.AttemptId && p.UserId == userId))
                .Select(x => new { x.AttemptId, x.QuestionId, x.SelectedOptionIndex, x.ResponseText, x.AnsweredAtUtc }).ToListAsync(cancellationToken),
            issueReports = await dbContext.ContentIssueReports.AsNoTracking().Where(x => x.ReportedBy == userId)
                .Select(x => new { x.LessonId, x.Category, x.Description, x.CreatedAtUtc }).ToListAsync(cancellationToken)
        });
    }

    public async Task<UserDeletionResult> DeleteOrAnonymizeUserDataAsync(
        Guid requestId,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var receipt = await dbContext.Set<DeletionReceipt>().FindAsync([requestId], cancellationToken);
        const string coverage = DeletionCoverage;
        if (receipt is not null && await dbContext.ProcessedMessages.AnyAsync(
            x => x.MessageId == requestId && x.HandlerName == coverage, cancellationToken))
            return new UserDeletionResult(ModuleName, receipt.RecordsDeleted, receipt.RecordsAnonymized);

        var deleted = receipt?.RecordsDeleted ?? 0;
        var anonymized = receipt?.RecordsAnonymized ?? 0;
        async Task<int> RemoveAsync<T>(IQueryable<T> rows) where T : class
        {
            var matches = await rows.ToListAsync(cancellationToken);
            dbContext.RemoveRange(matches);
            return matches.Count;
        }

        var emails = await dbContext.TeamMembers.Where(x => x.UserId == userId)
            .Select(x => x.Email.ToLower()).Distinct().ToListAsync(cancellationToken);
        if (profiles is not null && await profiles.FindAsync(userId, cancellationToken) is { } profile)
            emails.Add(profile.Email.Trim().ToLowerInvariant());

        // Keep other learners' records. An ownerless team cannot use an old subscription or invitation.
        var owned = await dbContext.Teams.Where(t => t.OwnerUserId == userId).ToListAsync(cancellationToken);
        var ownedIds = owned.Select(t => t.Id).ToArray();
        foreach (var team in owned)
        {
            dbContext.Entry(team).Property(t => t.OwnerUserId).CurrentValue = Guid.Empty;
            dbContext.Entry(team).Property(t => t.SubscriptionId).CurrentValue = null;
            dbContext.Entry(team).Property(t => t.Name).CurrentValue = "Unassigned team";
            anonymized++;
        }
        deleted += await RemoveAsync(dbContext.TeamInvitations.Where(x =>
            x.CreatedBy == userId || ownedIds.Contains(x.TeamId) || emails.Contains(x.Email.ToLower())));
        deleted += await RemoveAsync(dbContext.TeamMembers.Where(x => x.UserId == userId));
        deleted += await RemoveAsync(dbContext.LeaderboardOptIns.Where(x => x.UserId == userId));
        deleted += await RemoveAsync(dbContext.OfflineSyncEvents.Where(x => x.UserId == userId));
        deleted += await RemoveAsync(dbContext.UserAchievements.Where(x => x.UserId == userId));
        deleted += await RemoveAsync(dbContext.UserDailyChallenges.Where(x => x.UserId == userId));
        deleted += await RemoveAsync(dbContext.PlacementAnswers.Where(x =>
            dbContext.PlacementAttempts.Any(p => p.Id == x.AttemptId && p.UserId == userId)));
        deleted += await RemoveAsync(dbContext.PlacementAttempts.Where(x => x.UserId == userId));
        deleted += await RemoveAsync(dbContext.ContentIssueReports.Where(x => x.ReportedBy == userId));
        foreach (var assignment in await dbContext.TeamCourseAssignments.Where(x => x.AssignedBy == userId).ToListAsync(cancellationToken))
        {
            dbContext.Entry(assignment).Property(x => x.AssignedBy).CurrentValue = Guid.Empty;
            anonymized++;
        }
        foreach (var challenge in await dbContext.GroupChallenges.Where(x => x.CreatedBy == userId).ToListAsync(cancellationToken))
        {
            dbContext.Entry(challenge).Property(x => x.CreatedBy).CurrentValue = Guid.Empty;
            anonymized++;
        }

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

        var updated = new DeletionReceipt(requestId, deleted, anonymized);
        if (receipt is null) dbContext.Add(updated);
        else dbContext.Entry(receipt).CurrentValues.SetValues(updated);
        dbContext.ProcessedMessages.Add(new ProcessedMessage { MessageId = requestId, HandlerName = coverage, ProcessedAtUtc = nowUtc });
        var saved = await dbContext.SaveDeletionAsync(updated, cancellationToken, coverage);
        return new UserDeletionResult(ModuleName, saved.RecordsDeleted, saved.RecordsAnonymized);
    }
}
