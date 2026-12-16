using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Infrastructure.Persistence.Configurations;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace LangLab.Billing.Infrastructure.Persistence;

public sealed class BillingDbContext(DbContextOptions<BillingDbContext> options) : DbContext(options)
{
    public DbSet<BillingPlan> Plans => Set<BillingPlan>();
    public DbSet<BillingCustomer> Customers => Set<BillingCustomer>();
    public DbSet<CheckoutIntent> CheckoutIntents => Set<CheckoutIntent>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<WithdrawalConsent> WithdrawalConsents => Set<WithdrawalConsent>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<BillingWebhookEvent> WebhookEvents => Set<BillingWebhookEvent>();
    public DbSet<BillingPlanState> PlanStates => Set<BillingPlanState>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(BillingSchema.Name);

        modelBuilder.HasSequence<long>(BillingSchema.InvoiceNumberSequence, BillingSchema.Name)
            .StartsAt(BillingSchema.FirstInvoiceNumber)
            .IncrementsBy(BillingSchema.InvoiceNumberIncrement);

        modelBuilder.ApplyConfiguration(new BillingPlanConfiguration());
        modelBuilder.ApplyConfiguration(new BillingCustomerConfiguration());
        modelBuilder.ApplyConfiguration(new SubscriptionConfiguration());
        modelBuilder.ApplyConfiguration(new CheckoutIntentConfiguration());
        modelBuilder.ApplyConfiguration(new WithdrawalConsentConfiguration());
        modelBuilder.ApplyConfiguration(new InvoiceConfiguration());
        modelBuilder.ApplyConfiguration(new BillingWebhookEventConfiguration());
        modelBuilder.ApplyConfiguration(new DeletionReceiptConfiguration());
        modelBuilder.ConfigureOutboxTables(BillingSchema.Name);
        modelBuilder.ApplyConfiguration(new BillingPlanStateConfiguration());

        // Delivery scheduling is local to Billing. Other modules share the CLR outbox type.
        modelBuilder.ApplyConfiguration(new BillingOutboxMessageConfiguration());
    }
}
