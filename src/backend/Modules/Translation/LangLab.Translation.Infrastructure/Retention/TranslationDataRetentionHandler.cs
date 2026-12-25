using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Translation.Domain.Entities;
using LangLab.Translation.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Translation.Infrastructure.Retention;

public sealed class TranslationDataRetentionHandler(TranslationDbContext dbContext) : IDataRetentionHandler
{
    public const string DeletionCoverage = "translation.user-deletion.v1";
    public string ModuleName => "Translation";

    public static async Task<bool?> HasDeletionReceiptAsync(TranslationDbContext db, Guid id, CancellationToken ct)
    {
        if (!await db.ProcessedMessages.AnyAsync(p => p.MessageId == id && p.HandlerName == DeletionCoverage, ct))
            return false;
        return await db.Set<DeletionReceipt>().AnyAsync(r => r.Id == id, ct) ? true : null;
    }

    public async Task<DataPurgeResult> PurgeExpiredDataAsync(
        DataRetentionPolicyOptions policy,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var batchSize = Math.Clamp(policy.BatchSize, 50, 2000);
        var deleted = await GenerationWork.PurgeExpiredAsync(dbContext, nowUtc, batchSize, cancellationToken);
        var translationCutoff = nowUtc.AddDays(-Math.Max(1, policy.AiTranslationHistoryDays));

        var oldTranslations = await dbContext.TranslationEntries
            .Where(t => t.IdentityKey == null && t.CreatedAtUtc < translationCutoff)
            .OrderBy(t => t.CreatedAtUtc)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (oldTranslations.Count > 0)
        {
            dbContext.TranslationEntries.RemoveRange(oldTranslations);
            deleted += oldTranslations.Count;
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

        return new UserDataExportSection(ModuleName, new { translations });
    }

    public async Task<UserDeletionResult> DeleteOrAnonymizeUserDataAsync(
        Guid requestId,
        Guid userId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var receipt = await dbContext.Set<DeletionReceipt>().FindAsync([requestId], cancellationToken);
        if (receipt is not null && await dbContext.ProcessedMessages.AnyAsync(
            x => x.MessageId == requestId && x.HandlerName == DeletionCoverage, cancellationToken))
            return new UserDeletionResult(ModuleName, receipt.RecordsDeleted, receipt.RecordsAnonymized);

        var deleted = receipt?.RecordsDeleted ?? 0;
        var anonymized = receipt?.RecordsAnonymized ?? 0;

        var translations = await dbContext.TranslationEntries.Where(t => t.UserId == userId).ToListAsync(cancellationToken);
        if (translations.Count > 0)
        {
            dbContext.TranslationEntries.RemoveRange(translations);
            deleted += translations.Count;
        }

        var attempts = await dbContext.Set<TranslationAttempt>().Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        foreach (var attempt in attempts) attempt.UserId = null;
        anonymized += attempts.Count;

        var updated = new DeletionReceipt(requestId, deleted, anonymized);
        if (receipt is null) dbContext.Add(updated);
        else dbContext.Entry(receipt).CurrentValues.SetValues(updated);
        dbContext.ProcessedMessages.Add(new ProcessedMessage { MessageId = requestId, HandlerName = DeletionCoverage, ProcessedAtUtc = nowUtc });
        var saved = await dbContext.SaveDeletionAsync(updated, cancellationToken, DeletionCoverage);
        return new UserDeletionResult(ModuleName, saved.RecordsDeleted, saved.RecordsAnonymized);
    }
}
