using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class TranslationAttemptConfiguration : IEntityTypeConfiguration<TranslationAttempt>
{
    private const int ProviderMaxLength = 32;
    private const int CostUsdPrecision = 18;
    private const int CostUsdScale = 8;

    public void Configure(EntityTypeBuilder<TranslationAttempt> entity)
    {
        entity.HasIndex(x => new { x.Provider, x.StartedAtUtc });
        entity.HasIndex(x => new { x.UserId, x.StartedAtUtc });
        entity.Property(x => x.Provider).HasMaxLength(ProviderMaxLength);
        entity.Property(x => x.CostUsd).HasPrecision(CostUsdPrecision, CostUsdScale);
    }
}
