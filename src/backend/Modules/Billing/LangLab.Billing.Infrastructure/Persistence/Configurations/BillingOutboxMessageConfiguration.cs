using LangLab.Billing.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Billing.Infrastructure.Persistence.Configurations;

internal sealed class BillingOutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    private const string IndexFilter = "[ProcessedAtUtc] IS NULL AND [RequiresReview] = 0";

    public void Configure(EntityTypeBuilder<OutboxMessage> entity)
    {
        entity.Property(x => x.ProcessedAtUtc).IsConcurrencyToken();
        entity.Property(x => x.RetryCount).IsConcurrencyToken();
        entity.Property<DateTimeOffset?>(BillingPlanMessages.NextAttempt);
        entity.Property<bool>(BillingPlanMessages.Review).HasDefaultValue(false);
        entity.HasIndex(nameof(OutboxMessage.Type), BillingPlanMessages.NextAttempt, nameof(OutboxMessage.OccurredAtUtc))
            .HasFilter(IndexFilter);
    }
}
