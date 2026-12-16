using LangLab.Billing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Billing.Infrastructure.Persistence.Configurations;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    private const int InvoiceNumberMaxLength = 32;
    private const int KindMaxLength = 24;
    private const int PlanCodeMaxLength = 32;
    private const int CurrencyMaxLength = 8;
    private const int CountryCodeMaxLength = 8;
    private const int CustomerNameMaxLength = 200;
    private const int CustomerEmailMaxLength = 320;
    private const int CustomerVatNumberMaxLength = 64;
    private const int StatusMaxLength = 24;
    private const int ExternalPaymentIdMaxLength = 128;
    private const int VatRatePercentPrecision = 5;
    private const int VatRatePercentScale = 2;
    private const string TableName = "Invoices";
    private const string IndexFilter = "[ExternalPaymentId] IS NOT NULL AND [Kind] = N'Invoice'";

    public void Configure(EntityTypeBuilder<Invoice> entity)
    {
        entity.ToTable(TableName);
        entity.Property(x => x.RefundedCents).IsConcurrencyToken();
        entity.HasKey(x => x.Id);
        entity.Property(x => x.InvoiceNumber).HasMaxLength(InvoiceNumberMaxLength).IsRequired();
        entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(KindMaxLength).IsRequired();
        entity.Property(x => x.PlanCode).HasMaxLength(PlanCodeMaxLength).IsRequired();
        entity.Property(x => x.Currency).HasMaxLength(CurrencyMaxLength).IsRequired();
        entity.Property(x => x.VatRatePercent).HasPrecision(VatRatePercentPrecision, VatRatePercentScale);
        entity.Property(x => x.CountryCode).HasMaxLength(CountryCodeMaxLength).IsRequired();
        entity.Property(x => x.CustomerName).HasMaxLength(CustomerNameMaxLength).IsRequired();
        entity.Property(x => x.CustomerEmail).HasMaxLength(CustomerEmailMaxLength).IsRequired();
        entity.Property(x => x.CustomerVatNumber).HasMaxLength(CustomerVatNumberMaxLength);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired().IsConcurrencyToken();
        entity.Property(x => x.ExternalPaymentId).HasMaxLength(ExternalPaymentIdMaxLength);
        entity.HasIndex(x => x.InvoiceNumber).IsUnique();
        entity.HasIndex(x => x.ExternalPaymentId)
            .HasFilter(IndexFilter);
        entity.HasIndex(x => new { x.UserId, x.IssuedAtUtc });
    }
}
