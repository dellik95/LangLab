namespace LangLab.BuildingBlocks.Infrastructure.Recovery;

public enum RecoveryStatus { Preview, Applied, NoChange, NeedsReview, Stale, PendingDelivery }

public sealed record RecoveryResult(RecoveryStatus Status, object Evidence, string? Confirmation = null)
{
    public static RecoveryResult Review(string reason) => new(RecoveryStatus.NeedsReview, reason);
    public static RecoveryResult Stale() => new(RecoveryStatus.Stale, "Data changed. Refresh the preview.");
}
