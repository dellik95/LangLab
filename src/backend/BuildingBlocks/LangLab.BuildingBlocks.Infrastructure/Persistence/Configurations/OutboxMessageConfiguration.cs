using LangLab.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;

internal sealed class OutboxMessageConfiguration(string schema) : IEntityTypeConfiguration<OutboxMessage>
{
    private const string IndexFilter = "[DedupeKey] IS NOT NULL";

    public void Configure(EntityTypeBuilder<OutboxMessage> entity)
    {
        entity.ToTable(DatabaseConfiguration.OutboxMessagesTable, schema);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Type).HasMaxLength(DatabaseConfiguration.OutboxTypeMaxLength).IsRequired();
        entity.Property(x => x.PayloadJson).IsRequired();
        entity.Property(x => x.Error).HasMaxLength(DatabaseConfiguration.OutboxErrorMaxLength);
        entity.Property(x => x.DedupeKey).HasMaxLength(DatabaseConfiguration.OutboxDedupeKeyMaxLength);
        entity.HasIndex(x => x.ProcessedAtUtc);
        entity.HasIndex(x => x.DedupeKey).IsUnique().HasFilter(IndexFilter);
    }
}
