using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Recovery;

public sealed partial class RecoveryRunner
{
    private async Task<RecoveryResult> LearningAsync(RecoveryTarget target, string? confirmation, CancellationToken ct)
    {
        await using var identity = new IdentityDbContext(Options<IdentityDbContext>(IdentitySchema.Name, IdentitySchema.MigrationsHistoryTable));
        await using var db = new ContentDbContext(Options<ContentDbContext>(ContentSchema.Name, ContentSchema.MigrationsHistoryTable));
        var code = target.Language!.Trim().ToLowerInvariant();
        var language = LanguageCode.FromTrusted(code);
        if (!await db.Languages.AnyAsync(l => l.Code == language && l.IsEnabled, ct) ||
            !await identity.Users.AnyAsync(u => u.Id == target.Id && u.Status != UserStatus.Deleted, ct) ||
            await identity.DataRequests.AnyAsync(r => r.OwnerId == target.Id && r.Type == DataRequestType.Delete, ct))
            return Review("Unknown language, unavailable owner or deletion in progress.");

        var stats = await db.UserLanguageStats.SingleOrDefaultAsync(s => s.UserId == target.Id && s.TargetLanguage == language, ct);
        var xp = db.XpTransactions.AsNoTracking().Where(x => x.UserId == target.Id && x.TargetLanguage == language);
        var activity = db.LearningActivities.AsNoTracking().Where(a => a.UserId == target.Id && a.TargetLanguage == language);
        if (await xp.AnyAsync(x => x.Delta < 0 || x.RuleVersion != XpRulesV1.RuleVersion, ct) ||
            await activity.AnyAsync(a => a.DurationSec < 0 || a.DurationSec > ContentLimits.MaxActiveIntervalSeconds, ct))
            return Review("Unexpected ledger values or rule version.");

        var points = await xp.SumAsync(x => (long)x.Delta, ct);
        var lessons = await xp.LongCountAsync(x => x.EventType == XpEventType.LessonCompleted, ct);
        var seconds = await activity.SumAsync(x => (long)x.DurationSec, ct);
        if (points > int.MaxValue || lessons > int.MaxValue || seconds > int.MaxValue)
            return Review("Ledger exceeds the projection range.");

        var current = new { Points = stats?.TotalXp ?? 0, Lessons = stats?.CompletedLessonsCount ?? 0, Seconds = stats?.TotalStudySeconds ?? 0 };
        var evidence = new { Current = current, Ledger = new { points, lessons, seconds }, UpdatedAtUtc = stats?.UpdatedAtUtc };
        if (current.Points > points || current.Lessons > lessons || current.Seconds > seconds)
            return Review("The stored totals exceed retained history. Reconcile against archives.");
        if (current.Points == points && current.Lessons == lessons && current.Seconds == seconds)
            return new(RecoveryStatus.NoChange, evidence);
        if (Preview(target, evidence, confirmation) is { } preview) return preview;

        var now = time.GetUtcNow();
        if (stats is null)
        {
            stats = UserLanguageStats.Create(target.Id, language, now);
            db.UserLanguageStats.Add(stats);
        }
        stats.RestoreMinimumTotals((int)points, (int)lessons, (int)seconds, now);
        await db.SaveChangesAsync(ct);
        return new(RecoveryStatus.Applied, evidence);
    }
}
