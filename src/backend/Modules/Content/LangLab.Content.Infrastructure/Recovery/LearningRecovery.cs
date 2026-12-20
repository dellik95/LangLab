using LangLab.BuildingBlocks.Infrastructure.Recovery;
using static LangLab.BuildingBlocks.Infrastructure.Recovery.RecoveryResult;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Content.Infrastructure.Recovery;

public sealed class LearningRecovery(ContentDbContext db, TimeProvider time)
{
    public async Task<RecoveryResult> RunAsync(Guid id, string languageCode,
        Func<Task<bool>> stillEligible,
        Func<object, RecoveryResult?> preview, CancellationToken ct)
    {
        var language = LanguageCode.FromTrusted(languageCode.Trim().ToLowerInvariant());
        if (!await db.Languages.AnyAsync(l => l.Code == language && l.IsEnabled, ct))
            return Review("Unknown or disabled language.");

        var stats = await db.UserLanguageStats.SingleOrDefaultAsync(s => s.UserId == id && s.TargetLanguage == language, ct);
        var xp = db.XpTransactions.AsNoTracking().Where(x => x.UserId == id && x.TargetLanguage == language);
        var activity = db.LearningActivities.AsNoTracking().Where(a => a.UserId == id && a.TargetLanguage == language);
        if (await xp.AnyAsync(x => x.Delta < 0 || x.RuleVersion != XpRulesV1.RuleVersion, ct) ||
            await activity.AnyAsync(a => a.DurationSec < 0 || a.DurationSec > ContentLimits.MaxActiveIntervalSeconds, ct))
            return Review("Unexpected ledger values or rule version.");

        var points = await xp.SumAsync(x => (long)x.Delta, ct);
        var lessons = await xp.LongCountAsync(x => x.EventType == XpEventType.LessonCompleted, ct);
        var seconds = await activity.SumAsync(x => (long)x.DurationSec, ct);
        if (points > int.MaxValue || lessons > int.MaxValue || seconds > int.MaxValue)
            return Review("Ledger exceeds the projection range.");

        var current = new { Points = stats?.TotalXp ?? 0, Lessons = stats?.CompletedLessonsCount ?? 0, Seconds = stats?.TotalStudySeconds ?? 0 };
        var evidence = new { Current = current, Ledger = new { points, lessons, seconds }, RowVersion = stats is null ? null : db.Entry(stats).Property<byte[]>("RowVersion").CurrentValue };
        if (current.Points > points || current.Lessons > lessons || current.Seconds > seconds)
            return Review("The stored totals exceed retained history. Reconcile against archives.");
        if (current.Points == points && current.Lessons == lessons && current.Seconds == seconds)
            return new(RecoveryStatus.NoChange, evidence);
        if (preview(evidence) is { } pending) return pending;
        if (!await stillEligible()) return Stale();

        var now = time.GetUtcNow();
        if (stats is null)
        {
            stats = UserLanguageStats.Create(id, language, now);
            db.UserLanguageStats.Add(stats);
        }
        stats.RestoreMinimumTotals((int)points, (int)lessons, (int)seconds, now);
        await db.SaveChangesAsync(ct);
        return new(RecoveryStatus.Applied, evidence);
    }
}
