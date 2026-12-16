using LangLab.Billing.Domain.Entities;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Billing.Infrastructure.Persistence.Configurations;

internal sealed class CheckoutIntentConfiguration : IEntityTypeConfiguration<CheckoutIntent>
{
    private const int CountryCodeLength = 8;
    private const int MaskedIpLength = 64;
    private const int RatePrecision = 5;
    private const int RateScale = 2;

    public void Configure(EntityTypeBuilder<CheckoutIntent> entity)
    {
        entity.ToTable("CheckoutIntents");
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Id).ValueGeneratedNever();
        entity.HasOne(x => x.Subscription).WithOne().HasForeignKey<CheckoutIntent>(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
        entity.Property(x => x.KeyHash).HasMaxLength(DatabaseConfiguration.Sha256HexLength).IsUnicode(false);
        entity.Property(x => x.RequestHash).HasMaxLength(DatabaseConfiguration.Sha256HexLength).IsUnicode(false);
        entity.Property(x => x.CountryCode).HasMaxLength(CountryCodeLength);
        entity.Property(x => x.VatRatePercent).HasPrecision(RatePrecision, RateScale);
        entity.Property(x => x.MaskedIp).HasMaxLength(MaskedIpLength);
        entity.Property(x => x.Version).IsConcurrencyToken();
        entity.HasIndex(x => new { x.UserId, x.KeyHash }).IsUnique();
        entity.HasIndex(x => x.RetryUntilUtc);
    }
}
