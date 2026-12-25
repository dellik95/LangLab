using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Identity.Contracts.Privacy;
using LangLab.Placement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Placement.Infrastructure.Retention;

public sealed class PlacementDataRetentionHandler(PlacementDbContext dbContext) : IDataRetentionHandler
{
    public static async Task<bool?> HasDeletionReceiptAsync(PlacementDbContext db, Guid id, CancellationToken ct)
    {
        if (!await db.ProcessedMessages.AnyAsync(p => p.MessageId == id && p.HandlerName == DeletionCoverage, ct))
            return false;
        return await db.Set<DeletionReceipt>().AnyAsync(r => r.Id == id, ct) ? true : null;
    }

    public const string DeletionCoverage = "placement.user-deletion.v1";
    public string ModuleName => "Placement";

    public Task<DataPurgeResult> PurgeExpiredDataAsync(
        DataRetentionPolicyOptions policy,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new DataPurgeResult(ModuleName, 0, 0));

    public async Task<UserDataExportSection> ExportUserDataAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var placement = await dbContext.PlacementAttempts.AsNoTracking()
            .Where(x => x.UserId == userId)
            .Select(x => new { x.Id, x.StartedAtUtc, x.CompletedAtUtc, x.RecommendedLevel, x.ScorePercent })
            .ToListAsync(cancellationToken);

        var placementAnswers = await dbContext.PlacementAnswers.AsNoTracking()
            .Where(x => dbContext.PlacementAttempts.Any(p => p.Id == x.AttemptId && p.UserId == userId))
            .Select(x => new { x.AttemptId, x.QuestionId, x.SelectedOptionIndex, x.ResponseText, x.AnsweredAtUtc })
            .ToListAsync(cancellationToken);

        return new UserDataExportSection(ModuleName, new { placement, placementAnswers });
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

        var answers = await dbContext.PlacementAnswers
            .Where(x => dbContext.PlacementAttempts.Any(p => p.Id == x.AttemptId && p.UserId == userId))
            .ToListAsync(cancellationToken);
        if (answers.Count > 0) { dbContext.PlacementAnswers.RemoveRange(answers); deleted += answers.Count; }

        var attempts = await dbContext.PlacementAttempts.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        if (attempts.Count > 0) { dbContext.PlacementAttempts.RemoveRange(attempts); deleted += attempts.Count; }

        var updated = new DeletionReceipt(requestId, deleted, anonymized);
        if (receipt is null) dbContext.Add(updated);
        else dbContext.Entry(receipt).CurrentValues.SetValues(updated);
        dbContext.ProcessedMessages.Add(new ProcessedMessage { MessageId = requestId, HandlerName = DeletionCoverage, ProcessedAtUtc = nowUtc });
        var saved = await dbContext.SaveDeletionAsync(updated, cancellationToken, DeletionCoverage);
        return new UserDeletionResult(ModuleName, saved.RecordsDeleted, saved.RecordsAnonymized);
    }
}
