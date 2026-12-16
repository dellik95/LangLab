using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Teams;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    private const int NameMaxLength = 120;
    private const string TableName = "Teams";

    public void Configure(EntityTypeBuilder<Team> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Name).HasMaxLength(NameMaxLength).IsRequired();
        entity.Property(x => x.TargetLanguage).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.RowVersion).IsRowVersion();
        entity.HasIndex(x => x.OwnerUserId);
    }
}
