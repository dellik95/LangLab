using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    private const int KeyMaxLength = 128;
    private const int CategoryMaxLength = 48;
    private const int TypedValueMaxLength = 2000;
    private const string TableName = "SystemSettings";

    public void Configure(EntityTypeBuilder<SystemSetting> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Key);
        entity.Property(x => x.Key).HasMaxLength(KeyMaxLength).IsRequired();
        entity.Property(x => x.Category).HasMaxLength(CategoryMaxLength).IsRequired();
        entity.Property(x => x.TypedValue).HasMaxLength(TypedValueMaxLength).IsRequired();
    }
}
