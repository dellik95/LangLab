using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class AiQuotaConfiguration : IEntityTypeConfiguration<AiQuota>
{
    private const int MonthlySpendCapUsdPrecision = 10;
    private const int MonthlySpendCapUsdScale = 4;
    private const int CostUsdPrecision = 10;
    private const int CostUsdScale = 6;
    private const string TableName = "AiQuotas";

    public void Configure(EntityTypeBuilder<AiQuota> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
        entity.Property(x => x.PeriodKey).HasMaxLength(AiLimits.BucketMaxLength).IsRequired();
        entity.Property(x => x.MonthlySpendCapUsd).HasPrecision(MonthlySpendCapUsdPrecision, MonthlySpendCapUsdScale);
        entity.Property(x => x.SpentUsd).HasPrecision(CostUsdPrecision, CostUsdScale);
        entity.Property(x => x.ReservedUsd).HasPrecision(CostUsdPrecision, CostUsdScale);
        entity.Property(x => x.RowVersion).IsRowVersion();

        entity.HasIndex(x => new { x.UserId, x.AgentKey, x.PeriodKey }).IsUnique();
    }
}
