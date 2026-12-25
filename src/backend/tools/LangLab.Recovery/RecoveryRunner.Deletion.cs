using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Infrastructure.Persistence;
using LangLab.Ai.Infrastructure.Retention;
using LangLab.Community.Domain.Constants;
using LangLab.Community.Infrastructure.Persistence;
using LangLab.Community.Infrastructure.Retention;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Infrastructure.Persistence;
using LangLab.Content.Infrastructure.Retention;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Infrastructure.Persistence;
using LangLab.Identity.Infrastructure.Recovery;
using LangLab.Notifications.Domain.Constants;
using LangLab.Notifications.Infrastructure.Persistence;
using LangLab.Notifications.Infrastructure.Retention;
using LangLab.Placement.Domain.Constants;
using LangLab.Placement.Infrastructure.Persistence;
using LangLab.Placement.Infrastructure.Retention;
using LangLab.Translation.Domain.Constants;
using LangLab.Translation.Infrastructure.Persistence;
using LangLab.Translation.Infrastructure.Retention;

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
        await using var placement = new PlacementDbContext(Options<PlacementDbContext>(PlacementSchema.Name, PlacementSchema.MigrationsHistoryTable));
        await using var community = new CommunityDbContext(Options<CommunityDbContext>(CommunitySchema.Name, CommunitySchema.MigrationsHistoryTable));
        await using var notifications = new NotificationsDbContext(Options<NotificationsDbContext>(NotificationsSchema.Name, NotificationsSchema.MigrationsHistoryTable));
        await using var translation = new TranslationDbContext(Options<TranslationDbContext>(TranslationSchema.Name, TranslationSchema.MigrationsHistoryTable));
        var aiDone = await AiDataRetentionHandler.HasDeletionReceiptAsync(ai, target.Id, ct);
        var contentDone = await ContentDataRetentionHandler.HasDeletionReceiptAsync(content, target.Id, ct);
        var placementDone = await PlacementDataRetentionHandler.HasDeletionReceiptAsync(placement, target.Id, ct);
        var communityDone = await CommunityDataRetentionHandler.HasDeletionReceiptAsync(community, target.Id, ct);
        var notificationsDone = await NotificationsDataRetentionHandler.HasDeletionReceiptAsync(notifications, target.Id, ct);
        var translationDone = await TranslationDataRetentionHandler.HasDeletionReceiptAsync(translation, target.Id, ct);
        if (aiDone is null || contentDone is null || placementDone is null || communityDone is null || notificationsDone is null || translationDone is null)
            return Review("Deletion marker without its receipt.");
        var evidence = new
        {
            request.OwnerId,
            request.CompletedAtUtc,
            DeleteAiRemainder = !aiDone,
            DeleteContentRemainder = !contentDone,
            DeletePlacementRemainder = !placementDone,
            DeleteCommunityRemainder = !communityDone,
            DeleteNotificationsRemainder = !notificationsDone,
            DeleteTranslationRemainder = !translationDone
        };
        if (aiDone.Value && contentDone.Value && placementDone.Value && communityDone.Value && notificationsDone.Value && translationDone.Value)
            return new(RecoveryStatus.NoChange, evidence);
        if (Preview(target, evidence, confirmation) is { } preview) return preview;

        var now = time.GetUtcNow();
        if (!aiDone.Value) await new AiDataRetentionHandler(ai).DeleteOrAnonymizeUserDataAsync(target.Id, request.OwnerId, now, ct);
        if (!contentDone.Value) await new ContentDataRetentionHandler(content).DeleteOrAnonymizeUserDataAsync(target.Id, request.OwnerId, now, ct);
        if (!placementDone.Value) await new PlacementDataRetentionHandler(placement).DeleteOrAnonymizeUserDataAsync(target.Id, request.OwnerId, now, ct);
        if (!communityDone.Value) await new CommunityDataRetentionHandler(community).DeleteOrAnonymizeUserDataAsync(target.Id, request.OwnerId, now, ct);
        if (!notificationsDone.Value) await new NotificationsDataRetentionHandler(notifications).DeleteOrAnonymizeUserDataAsync(target.Id, request.OwnerId, now, ct);
        if (!translationDone.Value) await new TranslationDataRetentionHandler(translation).DeleteOrAnonymizeUserDataAsync(target.Id, request.OwnerId, now, ct);
        return new(RecoveryStatus.Applied, evidence);
    }
}
