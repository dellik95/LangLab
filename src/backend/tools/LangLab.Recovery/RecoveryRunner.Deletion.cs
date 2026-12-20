using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Retention;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Retention;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Recovery;
using LangLab.Identity.Infrastructure.Persistence;

namespace LangLab.Recovery;

public sealed partial class RecoveryRunner
{
    private async Task<RecoveryResult> DeletionAsync(RecoveryTarget target, string? confirmation, CancellationToken ct)
    {
        await using var identity = new IdentityDbContext(Options<IdentityDbContext>(IdentitySchema.Name, IdentitySchema.MigrationsHistoryTable));
        var request = await new IdentityRecovery(identity).FindDeletionAsync(target.Id, ct);
        if (request is null) return Review("Requires a completed deletion request and an already deleted account.");
        await using var ai = new AiDbContext(Options<AiDbContext>(AiSchema.Name, AiSchema.MigrationsHistoryTable));
        await using var content = new ContentDbContext(Options<ContentDbContext>(ContentSchema.Name, ContentSchema.MigrationsHistoryTable));
        var aiDone = await AiDataRetentionHandler.HasDeletionReceiptAsync(ai, target.Id, ct);
        var contentDone = await ContentDataRetentionHandler.HasDeletionReceiptAsync(content, target.Id, ct);
        if (aiDone is null || contentDone is null)
            return Review("Deletion marker without its receipt.");
        var evidence = new { request.OwnerId, request.CompletedAtUtc, DeleteAiRemainder = !aiDone, DeleteContentRemainder = !contentDone };
        if (aiDone.Value && contentDone.Value) return new(RecoveryStatus.NoChange, evidence);
        if (Preview(target, evidence, confirmation) is { } preview) return preview;

        var now = time.GetUtcNow();
        if (!aiDone.Value) await new AiDataRetentionHandler(ai).DeleteOrAnonymizeUserDataAsync(target.Id, request.OwnerId, now, ct);
        if (!contentDone.Value) await new ContentDataRetentionHandler(content).DeleteOrAnonymizeUserDataAsync(target.Id, request.OwnerId, now, ct);
        return new(RecoveryStatus.Applied, evidence);
    }
}
