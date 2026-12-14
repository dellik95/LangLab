using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class MfaRecoveryCodeConfiguration : IEntityTypeConfiguration<MfaRecoveryCode>
{
    private const int CodeHashMaxLength = 128;
    private const string TableName = "MfaRecoveryCodes";

    public void Configure(EntityTypeBuilder<MfaRecoveryCode> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.CodeHash).HasMaxLength(CodeHashMaxLength).IsRequired();
        entity.HasIndex(x => new { x.UserId, x.CodeHash });
    }
}
