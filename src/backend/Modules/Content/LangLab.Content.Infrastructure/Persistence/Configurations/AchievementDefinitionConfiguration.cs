using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class AchievementDefinitionConfiguration : IEntityTypeConfiguration<AchievementDefinition>
{
    private const int CodeMaxLength = 64;
    private const int CategoryMaxLength = 32;
    private const int IconMaxLength = 16;
    private const int TitleUkMaxLength = 120;
    private const int TitleEnMaxLength = 120;
    private const int DescriptionUkMaxLength = 300;
    private const int DescriptionEnMaxLength = 300;
    private const int MetricKeyMaxLength = 64;
    private const string TableName = "AchievementDefinitions";

    public void Configure(EntityTypeBuilder<AchievementDefinition> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Code).HasMaxLength(CodeMaxLength).IsRequired();
        entity.Property(x => x.Category).HasMaxLength(CategoryMaxLength).IsRequired();
        entity.Property(x => x.Icon).HasMaxLength(IconMaxLength).IsRequired();
        entity.Property(x => x.TitleUk).HasMaxLength(TitleUkMaxLength).IsRequired();
        entity.Property(x => x.TitleEn).HasMaxLength(TitleEnMaxLength).IsRequired();
        entity.Property(x => x.DescriptionUk).HasMaxLength(DescriptionUkMaxLength).IsRequired();
        entity.Property(x => x.DescriptionEn).HasMaxLength(DescriptionEnMaxLength).IsRequired();
        entity.Property(x => x.MetricKey).HasMaxLength(MetricKeyMaxLength).IsRequired();
        entity.HasIndex(x => x.Code).IsUnique();
    }
}
