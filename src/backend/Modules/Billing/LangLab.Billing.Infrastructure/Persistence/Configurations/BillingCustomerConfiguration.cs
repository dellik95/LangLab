using LangLab.Billing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Billing.Infrastructure.Persistence.Configurations;

internal sealed class BillingCustomerConfiguration : IEntityTypeConfiguration<BillingCustomer>
{
    private const int ProviderMaxLength = 32;
    private const int ExternalCustomerIdMaxLength = 128;
    private const int CountryCodeMaxLength = 8;
    private const int VatNumberMaxLength = 64;
    private const int BillingNameMaxLength = 200;
    private const int BillingEmailMaxLength = 320;
    private const string TableName = "Customers";

    public void Configure(EntityTypeBuilder<BillingCustomer> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Provider).HasMaxLength(ProviderMaxLength).IsRequired();
        entity.Property(x => x.ExternalCustomerId).HasMaxLength(ExternalCustomerIdMaxLength).IsRequired();
        entity.Property(x => x.CountryCode).HasMaxLength(CountryCodeMaxLength).IsRequired();
        entity.Property(x => x.VatNumber).HasMaxLength(VatNumberMaxLength);
        entity.Property(x => x.BillingName).HasMaxLength(BillingNameMaxLength).IsRequired();
        entity.Property(x => x.BillingEmail).HasMaxLength(BillingEmailMaxLength).IsRequired();
        entity.HasIndex(x => x.UserId).IsUnique();
    }
}
