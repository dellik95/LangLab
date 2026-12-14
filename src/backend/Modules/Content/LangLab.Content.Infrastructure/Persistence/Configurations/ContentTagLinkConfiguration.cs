using LangLab.Content.Domain.Taxonomy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ContentTagLinkConfiguration : IEntityTypeConfiguration<ContentTagLink>
{
    private const int EntityTypeMaxLength = 24;
    private const string TableName = "ContentTagLinks";

    public void Configure(EntityTypeBuilder<ContentTagLink> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.EntityType).HasMaxLength(EntityTypeMaxLength).IsRequired();
        entity.HasIndex(x => new { x.EntityType, x.EntityId, x.TagId }).IsUnique();
    }
}
