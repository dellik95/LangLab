using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Identity.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class IdentityOutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> entity)
    {
        entity.Property<Guid?>(EmailDeliveryPolicy.LeaseIdColumn).IsConcurrencyToken();
        entity.Property<DateTimeOffset?>(EmailDeliveryPolicy.LeaseExpiryColumn);
        entity.Property<bool?>(EmailDeliveryPolicy.DispatchStartedColumn);
        entity.Property(x => x.ProcessedAtUtc).IsConcurrencyToken();
        entity.Property(x => x.RetryCount).IsConcurrencyToken();
    }
}
