using LangLab.Billing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Billing.Infrastructure.Persistence.Configurations;

internal sealed class WithdrawalConsentConfiguration : IEntityTypeConfiguration<WithdrawalConsent>
{
    private const int CheckoutSessionIdMaxLength = 128;
    private const int CountryCodeMaxLength = 8;
    private const int WaiverTextVersionMaxLength = 64;
    private const int MaskedIpMaxLength = 64;
    private const int VatRatePercentPrecision = 5;
    private const int VatRatePercentScale = 2;
    private const string TableName = "WithdrawalConsents";

    public void Configure(EntityTypeBuilder<WithdrawalConsent> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.CheckoutSessionId).HasMaxLength(CheckoutSessionIdMaxLength).IsRequired();
        entity.Property(x => x.CountryCode).HasMaxLength(CountryCodeMaxLength).IsRequired();
        entity.Property(x => x.VatRatePercent).HasPrecision(VatRatePercentPrecision, VatRatePercentScale);
        entity.Property(x => x.WaiverTextVersion).HasMaxLength(WaiverTextVersionMaxLength).IsRequired();
        entity.Property(x => x.MaskedIp).HasMaxLength(MaskedIpMaxLength);
        entity.HasIndex(x => new { x.UserId, x.AcceptedAtUtc });
    }
}
