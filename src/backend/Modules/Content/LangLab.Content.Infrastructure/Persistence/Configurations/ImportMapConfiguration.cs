using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ImportMapConfiguration : IEntityTypeConfiguration<ImportMap>
{
    private const int TargetEntityTypeMaxLength = 32;
    private const string TableName = "ImportMaps";

    public void Configure(EntityTypeBuilder<ImportMap> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.SourceKey).HasMaxLength(ContentLimits.SourceKeyMaxLength).IsRequired();
        entity.Property(x => x.SourceHash).HasMaxLength(ContentLimits.SourceHashMaxLength).IsRequired();
        entity.Property(x => x.TargetEntityType).HasConversion<string>().HasMaxLength(TargetEntityTypeMaxLength).IsRequired();
        entity.HasIndex(x => x.SourceKey).IsUnique();
    }
}
