using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Placement.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Placement.Infrastructure.Persistence.Configurations;

internal sealed class PlacementAttemptConfiguration : IEntityTypeConfiguration<PlacementAttempt>
{
    private const int InstructionLocaleMaxLength = 16;
    private const int StatusMaxLength = 24;
    private const int CurrentBandMaxLength = 8;
    private const int RecommendedLevelMaxLength = 8;
    private const int SummaryMaxLength = 1000;
    private const string TableName = "PlacementAttempts";

    public void Configure(EntityTypeBuilder<PlacementAttempt> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ValidationLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.InstructionLocale).HasMaxLength(InstructionLocaleMaxLength).IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.CurrentBand).HasMaxLength(CurrentBandMaxLength).IsRequired();
        entity.Property(x => x.RecommendedLevel).HasMaxLength(RecommendedLevelMaxLength);
        entity.Property(x => x.Summary).HasMaxLength(SummaryMaxLength);
        entity.Property(x => x.StrengthsJson).IsRequired();
        entity.Property(x => x.FocusAreasJson).IsRequired();
        entity.Property(x => x.BreakdownJson).IsRequired();

        entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.Status, x.StartedAtUtc });

        entity.HasMany(x => x.Answers)
            .WithOne()
            .HasForeignKey(a => a.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
