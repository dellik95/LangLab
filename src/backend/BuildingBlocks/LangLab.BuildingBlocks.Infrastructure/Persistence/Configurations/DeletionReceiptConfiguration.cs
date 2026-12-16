using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.BuildingBlocks.Infrastructure.Persistence.Configurations;

public sealed class DeletionReceiptConfiguration : IEntityTypeConfiguration<DeletionReceipt>
{
    private const string TableName = "DeletionReceipts";

    public void Configure(EntityTypeBuilder<DeletionReceipt> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
    }
}
