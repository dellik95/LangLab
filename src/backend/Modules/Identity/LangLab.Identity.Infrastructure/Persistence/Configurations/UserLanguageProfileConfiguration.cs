using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class UserLanguageProfileConfiguration : IEntityTypeConfiguration<UserLanguageProfile>
{
    private const int OnboardingStepMaxLength = 32;
    private const string TableName = "UserLanguageProfiles";

    public void Configure(EntityTypeBuilder<UserLanguageProfile> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ValidationLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.LevelScale).HasMaxLength(ValidationLimits.LevelScaleMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength);
        entity.Property(x => x.OnboardingStep).HasConversion<string>().HasMaxLength(OnboardingStepMaxLength).IsRequired();
        entity.Property(x => x.GoalsJson).IsRequired();
        entity.Property(x => x.InterestsJson).IsRequired();
        entity.Property(x => x.RowVersion).IsRowVersion();
        entity.HasIndex(x => new { x.UserId, x.TargetLanguage }).IsUnique();
    }
}
