using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class FeatureFlagConfiguration : IEntityTypeConfiguration<FeatureFlag>
{
    private const int KeyMaxLength = 128;
    private const int ScopeMaxLength = 32;
    private const string TableName = "FeatureFlags";

    public void Configure(EntityTypeBuilder<FeatureFlag> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Key);
        entity.Property(x => x.Version).IsConcurrencyToken();
        entity.Property(x => x.Key).HasMaxLength(KeyMaxLength).IsRequired();
        entity.Property(x => x.Scope).HasMaxLength(ScopeMaxLength).IsRequired();
        entity.Property(x => x.TargetLanguage).HasMaxLength(ValidationLimits.LanguageCodeMaxLength);
        entity.Property(x => x.Description).HasMaxLength(FeatureFlag.DescriptionMaxLength).IsRequired();
    }
}
