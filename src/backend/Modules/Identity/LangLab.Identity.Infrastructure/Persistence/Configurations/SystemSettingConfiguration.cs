using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    private const string TableName = "SystemSettings";

    public void Configure(EntityTypeBuilder<SystemSetting> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Key);
        entity.Property(x => x.Version).IsConcurrencyToken();
        entity.Property(x => x.Key).HasMaxLength(SystemSetting.KeyMaxLength).IsRequired();
        entity.Property(x => x.Category).HasMaxLength(SystemSetting.CategoryMaxLength).IsRequired();
        entity.Property(x => x.TypedValue).HasMaxLength(SystemSetting.TypedValueMaxLength).IsRequired();
    }
}
