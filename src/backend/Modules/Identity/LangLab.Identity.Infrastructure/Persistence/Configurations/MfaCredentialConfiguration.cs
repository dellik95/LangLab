using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class MfaCredentialConfiguration : IEntityTypeConfiguration<MfaCredential>
{
    private const int SecretBase32MaxLength = 128;
    private const string TableName = "MfaCredentials";

    public void Configure(EntityTypeBuilder<MfaCredential> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.SecretBase32).HasMaxLength(SecretBase32MaxLength).IsRequired();
        entity.HasIndex(x => x.UserId).IsUnique();
    }
}
