using LangLab.Content.Domain.Taxonomy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ContentCategoryLinkConfiguration : IEntityTypeConfiguration<ContentCategoryLink>
{
    private const string TableName = "ContentCategoryLinks";

    public void Configure(EntityTypeBuilder<ContentCategoryLink> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => x.CourseId).IsUnique();
    }
}
