using LangLab.Content.Domain.Authoring;
using LangLab.Content.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class CustomBlockTemplateConfiguration : IEntityTypeConfiguration<CustomBlockTemplate>
{
    private const int NameMaxLength = 120;
    private const int DescriptionMaxLength = 500;
    private const int CategoryMaxLength = 32;
    private const int IconNameMaxLength = 48;
    private const string TableName = "CustomBlockTemplates";

    public void Configure(EntityTypeBuilder<CustomBlockTemplate> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Name).HasMaxLength(NameMaxLength).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(DescriptionMaxLength).IsRequired();
        entity.Property(x => x.Category).HasMaxLength(CategoryMaxLength).IsRequired();
        entity.Property(x => x.IconName).HasMaxLength(IconNameMaxLength).IsRequired();
        entity.Property(x => x.TargetLanguage).HasMaxLength(ContentLimits.LanguageCodeMaxLength);
        entity.Property(x => x.BlockJson).IsRequired();

        entity.HasIndex(x => new { x.TargetLanguage, x.Category });
        entity.HasIndex(x => x.CreatedAtUtc);
    }
}
