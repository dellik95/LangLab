using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Domain.Offline;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class OfflineSyncEventConfiguration : IEntityTypeConfiguration<OfflineSyncEvent>
{
    private const int ClientEventIdMaxLength = 128;
    private const int KindMaxLength = 32;
    private const int StatusMaxLength = 32;
    private const int ReasonMaxLength = 400;
    private const string TableName = "OfflineSyncEvents";

    public void Configure(EntityTypeBuilder<OfflineSyncEvent> entity)
    {
        entity.ToTable(TableName);
        entity.Property(x => x.PayloadHash).HasMaxLength(DatabaseConfiguration.Sha256HexLength);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.ClientEventId).HasMaxLength(ClientEventIdMaxLength).IsRequired();
        entity.Property(x => x.Kind).HasMaxLength(KindMaxLength).IsRequired();
        entity.Property(x => x.Status).HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.Reason).HasMaxLength(ReasonMaxLength);
        entity.HasIndex(x => new { x.UserId, x.ClientEventId }).IsUnique();
        entity.HasIndex(x => x.ProcessedAtUtc);
    }
}
