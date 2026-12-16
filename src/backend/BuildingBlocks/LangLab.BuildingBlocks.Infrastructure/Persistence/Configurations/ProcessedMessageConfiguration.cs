using LangLab.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;

internal sealed class ProcessedMessageConfiguration(string schema) : IEntityTypeConfiguration<ProcessedMessage>
{
    public void Configure(EntityTypeBuilder<ProcessedMessage> entity)
    {
        entity.ToTable(DatabaseConfiguration.ProcessedMessagesTable, schema);
        entity.HasKey(x => new { x.MessageId, x.HandlerName });
        entity.Property(x => x.HandlerName).HasMaxLength(DatabaseConfiguration.HandlerNameMaxLength).IsRequired();
    }
}
