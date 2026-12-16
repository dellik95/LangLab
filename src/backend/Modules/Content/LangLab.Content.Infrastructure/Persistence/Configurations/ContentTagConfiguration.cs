using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Taxonomy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ContentTagConfiguration : IEntityTypeConfiguration<ContentTag>
{
    private const int SlugMaxLength = 64;
    private const int NameMaxLength = 60;
    private const string TableName = "ContentTags";

    public void Configure(EntityTypeBuilder<ContentTag> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Slug).HasMaxLength(SlugMaxLength).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(NameMaxLength).IsRequired();
        entity.HasIndex(x => x.Slug).IsUnique();
    }
}
