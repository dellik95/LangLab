using LangLab.Billing.Domain.Entities;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Billing.Infrastructure.Persistence.Configurations;

internal sealed class BillingWebhookEventConfiguration : IEntityTypeConfiguration<BillingWebhookEvent>
{
    private const int ProviderMaxLength = 32;
    private const int ExternalEventIdMaxLength = 128;
    private const int EventTypeMaxLength = 100;
    private const int StatusMaxLength = 32;
    private const string TableName = "WebhookEvents";
    private const string IndexFilter = "[Status] = N'PendingPlanSync' AND [PendingPlanSubscriptionId] IS NOT NULL";

    public void Configure(EntityTypeBuilder<BillingWebhookEvent> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Provider).HasMaxLength(ProviderMaxLength).IsRequired();
        entity.Property(x => x.ExternalEventId).HasMaxLength(ExternalEventIdMaxLength).IsRequired();
        entity.Property(x => x.EventType).HasMaxLength(EventTypeMaxLength).IsRequired();
        entity.Property(x => x.PayloadHash).HasMaxLength(DatabaseConfiguration.Sha256HexLength).IsRequired();
        entity.Property(x => x.Status).HasMaxLength(StatusMaxLength).IsRequired().IsConcurrencyToken();
        entity.HasIndex(x => new { x.Provider, x.ExternalEventId }).IsUnique();
        entity.HasIndex(x => new { x.ProcessedAtUtc, x.Id })
            .HasFilter(IndexFilter);
    }
}
