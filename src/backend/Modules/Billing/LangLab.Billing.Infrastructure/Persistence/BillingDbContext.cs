using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.Billing.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Outbox;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LangLab.Billing.Infrastructure.Persistence;

public sealed class BillingDbContext(DbContextOptions<BillingDbContext> options) : DbContext(options)
{
    public DbSet<BillingPlan> Plans => Set<BillingPlan>();
    public DbSet<BillingCustomer> Customers => Set<BillingCustomer>();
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
            .StartsAt(1)
            .IncrementsBy(1);

        modelBuilder.Entity<BillingPlan>(entity =>
        {
            entity.ToTable("Plans");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Currency).HasMaxLength(8).IsRequired();
            entity.Property(x => x.StripeMonthlyPriceId).HasMaxLength(128);
            entity.Property(x => x.StripeAnnualPriceId).HasMaxLength(128);
            entity.Property(x => x.FeaturesJson).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();

            entity.HasData(
                BillingPlan.Create(
                    Guid.Parse("20000000-0000-0000-0000-000000000001"),
                    "free",
                    "Free",
                    monthlyPriceCents: 0,
                    annualPriceCents: 0,
                    featuresJson: """["courses.a1_a2","practice.basic","vocab.basic","streak.1_freeze"]""",
                    displayOrder: 1),
                BillingPlan.Create(
                    Guid.Parse("20000000-0000-0000-0000-000000000002"),
                    "premium",
                    "Premium",
                    monthlyPriceCents: 999,
                    annualPriceCents: 9588,
                    featuresJson: """["courses.all_levels","practice.unlimited","srs.fsrs5","ai.all_tools","streak.2_freezes"]""",
                    displayOrder: 2),
                BillingPlan.Create(
                    Guid.Parse("20000000-0000-0000-0000-000000000003"),
                    "team",
                    "Team",
                    monthlyPriceCents: 1999,
                    annualPriceCents: 19188,
                    featuresJson: """["courses.all_levels","practice.unlimited","srs.fsrs5","ai.extended_quota","team.reports"]""",
                    displayOrder: 3));
        });

        modelBuilder.Entity<BillingCustomer>(entity =>
        {
            entity.ToTable("Customers");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Provider).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ExternalCustomerId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.CountryCode).HasMaxLength(8).IsRequired();
            entity.Property(x => x.VatNumber).HasMaxLength(64);
            entity.Property(x => x.BillingName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.BillingEmail).HasMaxLength(320).IsRequired();
            entity.HasIndex(x => x.UserId).IsUnique();
        });

        modelBuilder.Entity<Subscription>(entity =>
        {
            entity.ToTable("Subscriptions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PlanCode).HasMaxLength(32).IsRequired();
            entity.Property(x => x.BillingCycle).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.Status)
                .HasConversion<string>()
                .IsConcurrencyToken()
                .HasMaxLength(24)
                .HasSentinel((SubscriptionStatus)(-1))
                .IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ExternalSubscriptionId).HasMaxLength(128).IsRequired().IsConcurrencyToken();
            entity.Property(x => x.CurrentPeriodEndUtc).IsConcurrencyToken();
            entity.Property(x => x.GracePeriodEndUtc).IsConcurrencyToken();
            entity.Property(x => x.GraceExpiredAtUtc).IsConcurrencyToken();
            entity.Property(x => x.NextCancellationAttemptUtc).IsConcurrencyToken();
            entity.Property(x => x.CancellationRequestId).IsConcurrencyToken();
            entity.HasIndex(x => x.NextCancellationAttemptUtc);
            entity.HasIndex(x => new { x.Status, x.GracePeriodEndUtc });
            entity.Property(x => x.CancelAtPeriodEnd).IsConcurrencyToken();
            entity.Property(x => x.CheckoutSessionId).HasMaxLength(128);
            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            entity.HasIndex(x => new { x.Provider, x.CheckoutSessionId }).IsUnique();
            entity.HasIndex(x => new { x.Provider, x.ExternalSubscriptionId }).IsUnique();
        });

        modelBuilder.Entity<WithdrawalConsent>(entity =>
        {
            entity.ToTable("WithdrawalConsents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CheckoutSessionId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.CountryCode).HasMaxLength(8).IsRequired();
            entity.Property(x => x.VatRatePercent).HasPrecision(5, 2);
            entity.Property(x => x.WaiverTextVersion).HasMaxLength(64).IsRequired();
            entity.Property(x => x.MaskedIp).HasMaxLength(64);
            entity.HasIndex(x => new { x.UserId, x.AcceptedAtUtc });
        });

        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.ToTable("Invoices");
            entity.Property(x => x.RefundedCents).IsConcurrencyToken();
            entity.HasKey(x => x.Id);
            entity.Property(x => x.InvoiceNumber).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.PlanCode).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Currency).HasMaxLength(8).IsRequired();
            entity.Property(x => x.VatRatePercent).HasPrecision(5, 2);
            entity.Property(x => x.CountryCode).HasMaxLength(8).IsRequired();
            entity.Property(x => x.CustomerName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.CustomerEmail).HasMaxLength(320).IsRequired();
            entity.Property(x => x.CustomerVatNumber).HasMaxLength(64);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired().IsConcurrencyToken();
            entity.Property(x => x.ExternalPaymentId).HasMaxLength(128);
            entity.HasIndex(x => x.InvoiceNumber).IsUnique();
            entity.HasIndex(x => x.ExternalPaymentId)
                .HasFilter("[ExternalPaymentId] IS NOT NULL AND [Kind] = N'Invoice'");
            entity.HasIndex(x => new { x.UserId, x.IssuedAtUtc });
        });

        modelBuilder.Entity<BillingWebhookEvent>(entity =>
        {
            entity.ToTable("WebhookEvents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Provider).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ExternalEventId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.EventType).HasMaxLength(100).IsRequired();
            entity.Property(x => x.PayloadHash).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired().IsConcurrencyToken();
            entity.HasIndex(x => new { x.Provider, x.ExternalEventId }).IsUnique();
            entity.HasIndex(x => new { x.ProcessedAtUtc, x.Id })
                .HasFilter("[Status] = N'PendingPlanSync' AND [PendingPlanSubscriptionId] IS NOT NULL");
        });

        modelBuilder.Entity<DeletionReceipt>().ToTable("DeletionReceipts").HasKey(x => x.Id);
        modelBuilder.ConfigureOutboxTables(BillingSchema.Name);
        modelBuilder.Entity<BillingPlanState>(entity =>
        {
            entity.ToTable("PlanStates");
            entity.HasKey(x => x.UserId);
            entity.Property(x => x.UserId).ValueGeneratedNever();
            entity.Property(x => x.Revision).IsConcurrencyToken();
        });

        // Delivery scheduling is local to Billing. Other modules share the CLR outbox type.
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.Property(x => x.ProcessedAtUtc).IsConcurrencyToken();
            entity.Property(x => x.RetryCount).IsConcurrencyToken();
            entity.Property<DateTimeOffset?>(BillingPlanMessages.NextAttempt);
            entity.Property<bool>(BillingPlanMessages.Review).HasDefaultValue(false);
            entity.HasIndex(nameof(OutboxMessage.Type), BillingPlanMessages.NextAttempt, nameof(OutboxMessage.OccurredAtUtc))
                .HasFilter("[ProcessedAtUtc] IS NULL AND [RequiresReview] = 0");
        });
    }
}
