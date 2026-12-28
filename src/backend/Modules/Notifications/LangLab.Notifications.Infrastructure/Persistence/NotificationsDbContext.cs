using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;
using LangLab.Notifications.Domain.Constants;
using LangLab.Notifications.Domain.Entities;
using LangLab.Notifications.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Notifications.Infrastructure.Persistence;

public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    public DbSet<ReminderPreference> ReminderPreferences => Set<ReminderPreference>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<ReminderDelivery> ReminderDeliveries => Set<ReminderDelivery>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(NotificationsSchema.Name);

        modelBuilder.ApplyConfiguration(new ReminderPreferenceConfiguration());
        modelBuilder.ApplyConfiguration(new PushSubscriptionConfiguration());
        modelBuilder.ApplyConfiguration(new ReminderDeliveryConfiguration());
        modelBuilder.ApplyConfiguration(new DeletionReceiptConfiguration());
        modelBuilder.ConfigureOutboxTables(NotificationsSchema.Name);
        modelBuilder.ApplyConfiguration(new NotificationsOutboxMessageConfiguration());
    }
}
