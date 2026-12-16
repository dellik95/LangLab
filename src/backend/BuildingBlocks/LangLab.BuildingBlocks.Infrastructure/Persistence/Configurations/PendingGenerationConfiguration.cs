using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;

public abstract class PendingGenerationConfiguration(string tableName) : IEntityTypeConfiguration<PendingGeneration>
{
    public void Configure(EntityTypeBuilder<PendingGeneration> entity)
    {
        entity.ToTable(tableName);
        entity.HasKey(x => x.Digest);
        entity.Property(x => x.Digest).HasMaxLength(DatabaseConfiguration.Sha256HexLength).IsUnicode(false);
        entity.Property(x => x.AttemptId).IsConcurrencyToken();
        entity.HasIndex(x => x.ExpiresAtUtc);
    }
}
