using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Retention;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Retention;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Enums;
using LangLab.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Recovery;

public sealed partial class RecoveryRunner
{
    private async Task<RecoveryResult> DeletionAsync(RecoveryTarget target, string? confirmation, CancellationToken ct)
    {
        await using var identity = new IdentityDbContext(Options<IdentityDbContext>(IdentitySchema.Name, IdentitySchema.MigrationsHistoryTable));
        var request = await (from r in identity.DataRequests.AsNoTracking()
                             join u in identity.Users on r.OwnerId equals u.Id
                             where r.Id == target.Id && r.Type == DataRequestType.Delete &&
                                 r.Status == DataRequestStatus.Completed && r.CompletedAtUtc != null && u.Status == UserStatus.Deleted
                             select new { r.OwnerId, r.CompletedAtUtc }).SingleOrDefaultAsync(ct);
        if (request is null) return Review("Requires a completed deletion request and an already deleted account.");
        await using var ai = new AiDbContext(Options<AiDbContext>(AiSchema.Name, AiSchema.MigrationsHistoryTable));
        await using var content = new ContentDbContext(Options<ContentDbContext>(ContentSchema.Name, ContentSchema.MigrationsHistoryTable));
        var aiDone = await ai.ProcessedMessages.AnyAsync(p => p.MessageId == target.Id && p.HandlerName == AiDataRetentionHandler.DeletionCoverage, ct);
        var contentDone = await content.ProcessedMessages.AnyAsync(p => p.MessageId == target.Id && p.HandlerName == ContentDataRetentionHandler.DeletionCoverage, ct);
        if ((aiDone && !await ai.Set<DeletionReceipt>().AnyAsync(r => r.Id == target.Id, ct)) ||
            (contentDone && !await content.Set<DeletionReceipt>().AnyAsync(r => r.Id == target.Id, ct)))
            return Review("Deletion marker without its receipt.");
        var evidence = new { request.OwnerId, request.CompletedAtUtc, DeleteAiRemainder = !aiDone, DeleteContentRemainder = !contentDone };
        if (aiDone && contentDone) return new(RecoveryStatus.NoChange, evidence);
        if (Preview(target, evidence, confirmation) is { } preview) return preview;

        var now = time.GetUtcNow();
        if (!aiDone) await new AiDataRetentionHandler(ai).DeleteOrAnonymizeUserDataAsync(target.Id, request.OwnerId, now, ct);
        if (!contentDone) await new ContentDataRetentionHandler(content).DeleteOrAnonymizeUserDataAsync(target.Id, request.OwnerId, now, ct);
        return new(RecoveryStatus.Applied, evidence);
    }
}
