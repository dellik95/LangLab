using LangLab.Content.Domain.Taxonomy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class LocalizedTextConfiguration : IEntityTypeConfiguration<LocalizedText>
{
    private const int EntityTypeMaxLength = 24;
    private const int FieldMaxLength = 32;
    private const int LocaleMaxLength = 16;
    private const int ValueMaxLength = 2000;
    private const string TableName = "LocalizedTexts";

    public void Configure(EntityTypeBuilder<LocalizedText> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.EntityType).HasMaxLength(EntityTypeMaxLength).IsRequired();
        entity.Property(x => x.Field).HasMaxLength(FieldMaxLength).IsRequired();
        entity.Property(x => x.Locale).HasMaxLength(LocaleMaxLength).IsRequired();
        entity.Property(x => x.Value).HasMaxLength(ValueMaxLength).IsRequired();
        entity.HasIndex(x => new { x.EntityType, x.EntityId, x.Field, x.Locale }).IsUnique();
    }
}
