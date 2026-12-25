using LangLab.Translation.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Translation.Infrastructure.Persistence.Configurations;

internal sealed class TranslationAttemptConfiguration : IEntityTypeConfiguration<TranslationAttempt>
{
    private const int ProviderMaxLength = 32;
    private const int OperationMaxLength = 32;
    private const int RegionMaxLength = 40;
    private const int RequestIdMaxLength = 128;
    private const int UnitTypeMaxLength = 24;
    private const int CurrencyMaxLength = 8;
    private const int StatusMaxLength = 32;
    private const int PricePrecision = 12;
    private const int PriceScale = 4;
    private const int CostUsdPrecision = 18;
    private const int CostUsdScale = 8;

    public void Configure(EntityTypeBuilder<TranslationAttempt> entity)
    {
        entity.HasIndex(x => new { x.Provider, x.StartedAtUtc });
        entity.HasIndex(x => new { x.UserId, x.StartedAtUtc });
        entity.HasIndex(x => new { x.Status, x.StartedAtUtc });
        entity.Property(x => x.Provider).HasMaxLength(ProviderMaxLength);
        entity.Property(x => x.Operation).HasMaxLength(OperationMaxLength).IsUnicode(false);
        entity.Property(x => x.Region).HasMaxLength(RegionMaxLength).IsUnicode(false);
        entity.Property(x => x.CommandRequestId).HasMaxLength(RequestIdMaxLength).IsUnicode(false);
        entity.Property(x => x.UnitType).HasMaxLength(UnitTypeMaxLength).IsUnicode(false);
        entity.Property(x => x.Currency).HasMaxLength(CurrencyMaxLength).IsUnicode(false);
        entity.Property(x => x.Status).HasMaxLength(StatusMaxLength).IsUnicode(false);
        entity.Property(x => x.PricePerMillionSnapshot).HasPrecision(PricePrecision, PriceScale);
        entity.Property(x => x.CostUsd).HasPrecision(CostUsdPrecision, CostUsdScale);
    }
}
