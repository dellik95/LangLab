using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Billing.Infrastructure.Persistence.Configurations;

internal sealed class BillingWebhookEventConfiguration : IEntityTypeConfiguration<BillingWebhookEvent>
{
    private const int ProviderMaxLength = 32;
    private const int StatusMaxLength = 32;
    private const string TableName = "WebhookEvents";
    private const string PlanSyncFilter = $"[Status] = N'{BillingWebhookEvent.PendingPlanSync}' AND [PendingPlanSubscriptionId] IS NOT NULL";
    private const string ReconciliationFilter = $"[Status] = N'{BillingWebhookEvent.PendingReconciliation}' AND [RequiresReview] = 0";

    public void Configure(EntityTypeBuilder<BillingWebhookEvent> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Provider).HasMaxLength(ProviderMaxLength).IsRequired();
        entity.Property(x => x.ExternalEventId).HasMaxLength(BillingLimits.ExternalIdMaxLength).IsRequired();
        entity.Property(x => x.EventType).HasMaxLength(BillingLimits.WebhookEventTypeMaxLength).IsRequired();
        entity.Property(x => x.PayloadHash).HasMaxLength(DatabaseConfiguration.Sha256HexLength).IsRequired();
        entity.Property(x => x.SignedObjectHash).HasMaxLength(DatabaseConfiguration.Sha256HexLength).IsUnicode(false);
        entity.Property(x => x.ReconciliationAttempts).IsConcurrencyToken();
        entity.Property(x => x.RequiresReview).IsConcurrencyToken();
        entity.HasIndex(x => new { x.Provider, x.NextReconciliationAtUtc, x.Id })
            .HasFilter(ReconciliationFilter);
        entity.Property(x => x.Status).HasMaxLength(StatusMaxLength).IsRequired().IsConcurrencyToken();
        entity.HasIndex(x => new { x.Provider, x.ExternalEventId }).IsUnique();
        entity.HasIndex(x => new { x.ProcessedAtUtc, x.Id })
            .HasFilter(PlanSyncFilter);
    }
}
