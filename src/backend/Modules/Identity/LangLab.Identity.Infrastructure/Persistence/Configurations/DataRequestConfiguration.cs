using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class DataRequestConfiguration : IEntityTypeConfiguration<DataRequest>
{
    private const int TypeMaxLength = 24;
    private const int StatusMaxLength = 24;
    private const int DownloadTokenMaxLength = 128;
    private const string TableName = "DataRequests";

    public void Configure(EntityTypeBuilder<DataRequest> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(TypeMaxLength).IsRequired();
        entity.Property(x => x.Status).IsConcurrencyToken().HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.DownloadToken).HasMaxLength(DownloadTokenMaxLength);
        entity.HasIndex(x => new { x.OwnerId, x.CreatedAtUtc });
        entity.HasIndex(x => x.ExpiresAtUtc);
    }
}
