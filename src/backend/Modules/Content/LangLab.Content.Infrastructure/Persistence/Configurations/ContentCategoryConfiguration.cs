using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Taxonomy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ContentCategoryConfiguration : IEntityTypeConfiguration<ContentCategory>
{
    private const int SlugMaxLength = 64;
    private const int NameMaxLength = 80;
    private const int DescriptionMaxLength = 400;
    private const string TableName = "ContentCategories";

    public void Configure(EntityTypeBuilder<ContentCategory> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Slug).HasMaxLength(SlugMaxLength).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(NameMaxLength).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(DescriptionMaxLength).IsRequired();
        entity.HasIndex(x => x.Slug).IsUnique();
    }
}
