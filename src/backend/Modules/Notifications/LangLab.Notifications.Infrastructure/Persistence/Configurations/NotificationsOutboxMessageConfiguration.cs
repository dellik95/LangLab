using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.Notifications.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Notifications.Infrastructure.Persistence.Configurations;

internal sealed class NotificationsOutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> entity)
    {
        entity.Property<Guid?>(NotificationsDeliveryPolicy.LeaseIdColumn).IsConcurrencyToken();
        entity.Property<DateTimeOffset?>(NotificationsDeliveryPolicy.LeaseExpiryColumn);
        entity.Property<bool?>(NotificationsDeliveryPolicy.DispatchStartedColumn);
        entity.Property(x => x.ProcessedAtUtc).IsConcurrencyToken();
        entity.Property(x => x.RetryCount).IsConcurrencyToken();
    }
}
