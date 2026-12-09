using LangLab.Billing.Domain.Constants;
using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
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
                .HasMaxLength(24)
                .HasSentinel((SubscriptionStatus)(-1))
                .IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ExternalSubscriptionId).HasMaxLength(128).IsRequired();
            entity.Property(x => x.CheckoutSessionId).HasMaxLength(128);
            entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
            entity.HasIndex(x => x.CheckoutSessionId);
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
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.ExternalPaymentId).HasMaxLength(128);
            entity.HasIndex(x => x.InvoiceNumber).IsUnique();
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
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.Provider, x.ExternalEventId }).IsUnique();
        });

        modelBuilder.Entity<DeletionReceipt>().ToTable("DeletionReceipts").HasKey(x => x.Id);
        modelBuilder.ConfigureOutboxTables(BillingSchema.Name);
    }
}

public sealed class BillingDbContextFactory : IDesignTimeDbContextFactory<BillingDbContext>
{
    public BillingDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<BillingDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("LANGLAB_CONNECTION_STRING")
            ?? DatabaseConfiguration.DesignTimeConnectionString;

        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsHistoryTable(BillingSchema.MigrationsHistoryTable, BillingSchema.Name));

        return new BillingDbContext(optionsBuilder.Options);
    }
}
