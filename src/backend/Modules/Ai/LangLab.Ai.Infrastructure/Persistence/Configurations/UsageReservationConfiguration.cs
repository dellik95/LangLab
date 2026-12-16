using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class UsageReservationConfiguration : IEntityTypeConfiguration<UsageReservation>
{
    private const int StateMaxLength = 24;
    private const int CostUsdPrecision = 10;
    private const int CostUsdScale = 6;
    private const string TableName = "UsageReservations";

    public void Configure(EntityTypeBuilder<UsageReservation> entity)
    {
        entity.ToTable(TableName);
        entity.Property(x => x.ReservedUsd).HasPrecision(CostUsdPrecision, CostUsdScale);
        entity.Property(x => x.RequestHash).HasMaxLength(DatabaseConfiguration.Sha256HexLength);
        entity.Property(x => x.State).IsConcurrencyToken();
        entity.HasIndex(x => new { x.State, x.UpdatedAtUtc });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.RequestId).HasMaxLength(AiLimits.RequestIdMaxLength).IsRequired();
        entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
        entity.Property(x => x.Bucket).HasMaxLength(AiLimits.BucketMaxLength).IsRequired();
        entity.Property(x => x.State).HasConversion<string>().HasMaxLength(StateMaxLength).IsRequired();
        entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

        entity.HasIndex(x => new { x.UserId, x.RequestId }).IsUnique();
        entity.HasIndex(x => new { x.UserId, x.AgentKey, x.Bucket });
    }
}
