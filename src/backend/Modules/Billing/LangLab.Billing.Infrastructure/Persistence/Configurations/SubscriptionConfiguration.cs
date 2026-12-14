using LangLab.Billing.Domain.Entities;
using LangLab.Billing.Domain.Enums;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Billing.Infrastructure.Persistence.Configurations;

internal sealed class SubscriptionConfiguration : IEntityTypeConfiguration<Subscription>
{
    private const int PlanCodeMaxLength = 32;
    private const int BillingCycleMaxLength = 24;
    private const int StatusMaxLength = 24;
    private const int ProviderMaxLength = 32;
    private const int ExternalSubscriptionIdMaxLength = 128;
    private const int CheckoutSessionIdMaxLength = 128;
    private const string TableName = "Subscriptions";

    public void Configure(EntityTypeBuilder<Subscription> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.PlanCode).HasMaxLength(PlanCodeMaxLength).IsRequired();
        entity.Property(x => x.BillingCycle).HasConversion<string>().HasMaxLength(BillingCycleMaxLength).IsRequired();
        entity.Property(x => x.Status)
            .HasConversion<string>()
            .IsConcurrencyToken()
            .HasMaxLength(StatusMaxLength)
            .HasSentinel((SubscriptionStatus)DatabaseConfiguration.UnsetEnumValue)
            .IsRequired();
        entity.Property(x => x.Provider).HasMaxLength(ProviderMaxLength).IsRequired();
        entity.Property(x => x.ExternalSubscriptionId).HasMaxLength(ExternalSubscriptionIdMaxLength).IsRequired().IsConcurrencyToken();
        entity.Property(x => x.CurrentPeriodEndUtc).IsConcurrencyToken();
        entity.Property(x => x.GracePeriodEndUtc).IsConcurrencyToken();
        entity.Property(x => x.GraceExpiredAtUtc).IsConcurrencyToken();
        entity.Property(x => x.NextCancellationAttemptUtc).IsConcurrencyToken();
        entity.Property(x => x.CancellationRequestId).IsConcurrencyToken();
        entity.HasIndex(x => x.NextCancellationAttemptUtc);
        entity.HasIndex(x => new { x.Status, x.GracePeriodEndUtc });
        entity.Property(x => x.CancelAtPeriodEnd).IsConcurrencyToken();
        entity.Property(x => x.CheckoutSessionId).HasMaxLength(CheckoutSessionIdMaxLength);
        entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.Provider, x.CheckoutSessionId }).IsUnique();
        entity.HasIndex(x => new { x.Provider, x.ExternalSubscriptionId }).IsUnique();
    }
}
