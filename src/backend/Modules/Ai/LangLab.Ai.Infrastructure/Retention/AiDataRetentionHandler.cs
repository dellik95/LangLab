using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.Ai.Domain.Enums;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Ai.Infrastructure.Retention;

public sealed class AiDataRetentionHandler(AiDbContext dbContext) : IDataRetentionHandler
{
    public static async Task<bool?> HasDeletionReceiptAsync(AiDbContext db, Guid id, CancellationToken ct)
    {
        if (!await db.ProcessedMessages.AnyAsync(p => p.MessageId == id && p.HandlerName == DeletionCoverage, ct))
            return false;
        return await db.Set<DeletionReceipt>().AnyAsync(r => r.Id == id, ct) ? true : null;
    }


    public const string DeletionCoverage = "ai.user-deletion.v2";
    public string ModuleName => "Ai";

    public async Task<DataPurgeResult> PurgeExpiredDataAsync(
        DataRetentionPolicyOptions policy,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var batchSize = Math.Clamp(policy.BatchSize, 50, 2000);
        var deleted = await GenerationWork.PurgeExpiredAsync(dbContext, nowUtc, batchSize, cancellationToken);
        var translationCutoff = nowUtc.AddDays(-Math.Max(1, policy.AiTranslationHistoryDays));
        var reservationCutoff = nowUtc - AiLimits.ReservationRetention;
        await new EfAiRepository(dbContext).ReleaseExpiredAsync(nowUtc, null, batchSize, cancellationToken);

        // 1. Purge translation history older than 180 days (#117)
        var oldTranslations = await dbContext.TranslationEntries
            .Where(t => t.IdentityKey == null && t.CreatedAtUtc < translationCutoff)
            .OrderBy(t => t.CreatedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (oldTranslations.Count > 0)
        {
            dbContext.TranslationEntries.RemoveRange(oldTranslations);
            deleted += oldTranslations.Count;
        }

        // 1b. Purge AI Tutor conversations & exercise generation jobs older than retention window (#40, #117)
        var oldConversations = await dbContext.AiConversations
            .Where(c => c.UpdatedAtUtc < translationCutoff)
            .OrderBy(c => c.UpdatedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (oldConversations.Count > 0)
        {
            dbContext.AiConversations.RemoveRange(oldConversations);
            deleted += oldConversations.Count;
        }

        var oldJobs = await dbContext.GenerationJobs
            .Where(j => j.Status != GenerationJobStatus.Pending && j.CreatedAtUtc < translationCutoff)
            .OrderBy(j => j.CreatedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (oldJobs.Count > 0)
        {
            dbContext.GenerationJobs.RemoveRange(oldJobs);
            deleted += oldJobs.Count;
        }

        var oldRoleplays = await dbContext.RoleplaySessions
            .Where(r => r.UpdatedAtUtc < translationCutoff)
            .OrderBy(r => r.UpdatedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (oldRoleplays.Count > 0)
        {
            dbContext.RoleplaySessions.RemoveRange(oldRoleplays);
            deleted += oldRoleplays.Count;
        }

        var oldReviews = await dbContext.WritingReviews
            .Where(w => w.CreatedAtUtc < translationCutoff)
            .OrderBy(w => w.CreatedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (oldReviews.Count > 0)
        {
            dbContext.WritingReviews.RemoveRange(oldReviews);
            deleted += oldReviews.Count;
        }

        // 1c. GDPR 30-day automatic audio deletion for SpeechAttempts (#90, #117)
        var expiredSpeechAudio = await dbContext.SpeechAttempts
            .Where(s => s.ExpiresAtUtc <= nowUtc && s.AudioData != null)
            .OrderBy(s => s.ExpiresAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        foreach (var attempt in expiredSpeechAudio)
        {
            attempt.DeleteAudio(nowUtc);
            deleted++;
        }

        // Keep the paid result until its matching exercise job is finalized.
        var oldReservations = await dbContext.UsageReservations
            .Where(r => r.State != ReservationState.Reserved && r.UpdatedAtUtc < reservationCutoff)
            .Where(r => r.AgentKey != AiAgentKeys.ExerciseGenerator || r.State != ReservationState.Committed ||
                !dbContext.GenerationJobs.Any(j => j.UserId == r.UserId && j.Status == GenerationJobStatus.Pending &&
                    r.RequestId == GenerationJob.AgentRequestPrefix + j.Id.ToString().Replace("-", "").ToLower()))
            .OrderBy(r => r.CreatedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (oldReservations.Count > 0)
        {
            dbContext.UsageReservations.RemoveRange(oldReservations);
            deleted += oldReservations.Count;
        }

        if (deleted > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new DataPurgeResult(ModuleName, deleted, 0);
    }

    public async Task<UserDataExportSection> ExportUserDataAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var translations = await dbContext.TranslationEntries
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Select(t => new
            {
                t.Id,
                t.SourceLanguage,
                t.TargetLanguage,
                t.LevelCode,
                t.SourceText,
                t.TranslatedText,
                t.Context,
                t.ExplanationJson,
                t.Provider,
                t.UpdatedAtUtc,
                t.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        var quotas = await dbContext.AiQuotas
            .AsNoTracking()
            .Where(q => q.UserId == userId)
            .Select(q => new
            {
                q.AgentKey,
                q.PeriodKey,
                q.UsedTokens,
                q.MonthlyTokenLimit
            })
            .ToListAsync(cancellationToken);

        var reports = await dbContext.AiSafetyReports
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .Select(r => new
            {
                r.Id,
                r.AgentKey,
                r.TraceId,
                r.Reason,
                status = r.Status.ToString(),
                r.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        return new UserDataExportSection(ModuleName, new
        {
            translations,
            quotas,
            safetyReports = reports,
            workflows = await dbContext.AgentWorkflowRuns.AsNoTracking().Where(x => x.UserId == userId)
                .Select(x => new { x.Id, x.WorkflowKind, x.TargetLanguage, x.Status, x.TotalTokens, x.CreatedAtUtc, x.CompletedAtUtc })
                .ToListAsync(cancellationToken)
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

        var workflows = await dbContext.AgentWorkflowRuns.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        dbContext.AgentWorkflowRuns.RemoveRange(workflows);
        deleted += workflows.Count;

        var translations = await dbContext.TranslationEntries.Where(t => t.UserId == userId).ToListAsync(cancellationToken);
        if (translations.Count > 0) { dbContext.TranslationEntries.RemoveRange(translations); deleted += translations.Count; }

        var conversations = await dbContext.AiConversations.Where(c => c.OwnerId == userId).ToListAsync(cancellationToken);
        if (conversations.Count > 0) { dbContext.AiConversations.RemoveRange(conversations); deleted += conversations.Count; }

        var generationJobs = await dbContext.GenerationJobs.Where(j => j.UserId == userId).ToListAsync(cancellationToken);
        if (generationJobs.Count > 0) { dbContext.GenerationJobs.RemoveRange(generationJobs); deleted += generationJobs.Count; }

        var roleplaySessions = await dbContext.RoleplaySessions.Where(r => r.OwnerUserId == userId).ToListAsync(cancellationToken);
        if (roleplaySessions.Count > 0) { dbContext.RoleplaySessions.RemoveRange(roleplaySessions); deleted += roleplaySessions.Count; }

        var writingReviews = await dbContext.WritingReviews.Where(w => w.OwnerUserId == userId).ToListAsync(cancellationToken);
        if (writingReviews.Count > 0) { dbContext.WritingReviews.RemoveRange(writingReviews); deleted += writingReviews.Count; }

        var studyPlans = await dbContext.StudyPlans.Where(p => p.OwnerUserId == userId).ToListAsync(cancellationToken);
        if (studyPlans.Count > 0) { dbContext.StudyPlans.RemoveRange(studyPlans); deleted += studyPlans.Count; }

        var speechAttempts = await dbContext.SpeechAttempts.Where(s => s.OwnerUserId == userId).ToListAsync(cancellationToken);
        if (speechAttempts.Count > 0) { dbContext.SpeechAttempts.RemoveRange(speechAttempts); deleted += speechAttempts.Count; }

        var reservations = await dbContext.UsageReservations.Where(r => r.UserId == userId).ToListAsync(cancellationToken);
        if (reservations.Count > 0) { dbContext.UsageReservations.RemoveRange(reservations); deleted += reservations.Count; }

        var quotas = await dbContext.AiQuotas.Where(q => q.UserId == userId).ToListAsync(cancellationToken);
        if (quotas.Count > 0) { dbContext.AiQuotas.RemoveRange(quotas); deleted += quotas.Count; }

        var reports = await dbContext.AiSafetyReports.Where(r => r.UserId == userId).ToListAsync(cancellationToken);
        if (reports.Count > 0) { dbContext.AiSafetyReports.RemoveRange(reports); deleted += reports.Count; }

        var attempts = await dbContext.Set<TranslationAttempt>().Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        foreach (var attempt in attempts) attempt.UserId = null;
        anonymized += attempts.Count;

        // Anonymize execution cost logs while retaining aggregate model/cost accounting (GDPR-compliant)
        var logs = await dbContext.AiExecutionLogs.Where(l => l.UserId == userId).ToListAsync(cancellationToken);
        foreach (var log in logs)
        {
            dbContext.Entry(log).Property(x => x.UserId).CurrentValue = Guid.Empty;
            dbContext.Entry(log).Property(x => x.TraceId).CurrentValue = string.Empty;
            dbContext.Entry(log).Property(x => x.RequestId).CurrentValue = log.Id.ToString("N");
            anonymized++;
        }

        var updated = new DeletionReceipt(requestId, deleted, anonymized);
        if (receipt is null) dbContext.Add(updated);
        else dbContext.Entry(receipt).CurrentValues.SetValues(updated);
        dbContext.ProcessedMessages.Add(new ProcessedMessage { MessageId = requestId, HandlerName = coverage, ProcessedAtUtc = nowUtc });
        var saved = await dbContext.SaveDeletionAsync(updated, cancellationToken, coverage);
        return new UserDeletionResult(ModuleName, saved.RecordsDeleted, saved.RecordsAnonymized);
    }
}
