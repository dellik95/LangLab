using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class RewardRuleVersionConfiguration : IEntityTypeConfiguration<RewardRuleVersion>
{
    private const int NotesMaxLength = 500;
    private const string TableName = "RewardRuleVersions";

    public void Configure(EntityTypeBuilder<RewardRuleVersion> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Notes).HasMaxLength(NotesMaxLength).IsRequired();
        entity.HasIndex(x => x.Version).IsUnique();
    }
}
