using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class TranslationEntryConfiguration : IEntityTypeConfiguration<TranslationEntry>
{
    private const int GenerationCostUsdPrecision = 18;
    private const int GenerationCostUsdScale = 8;
    private const string TableName = "TranslationEntries";
    private const string DefaultChangeHistoryJson = "[]";

    public void Configure(EntityTypeBuilder<TranslationEntry> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.RequestId).HasMaxLength(AiLimits.RequestIdMaxLength).IsRequired();
        entity.Property(x => x.SourceLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
        entity.HasIndex(x => new { x.UserId, x.IdentityKey }).IsUnique();
        entity.Property(x => x.Operation).HasMaxLength(32).IsUnicode(false);
        entity.Property(x => x.QualityStatus).HasMaxLength(24).IsUnicode(false).HasDefaultValue("verified");
        entity.Property(x => x.IdentityKey).HasMaxLength(DatabaseConfiguration.Sha256HexLength).IsUnicode(false);
        entity.Property(x => x.GenerationCostUsd).HasPrecision(GenerationCostUsdPrecision, GenerationCostUsdScale);
        entity.Property(x => x.Revision).IsConcurrencyToken();
        entity.Property(x => x.ChangeHistoryJson).HasDefaultValue(DefaultChangeHistoryJson);
        entity.Property(x => x.SourceText).HasMaxLength(AiLimits.TranslationTextMaxLength).IsRequired();
        entity.Property(x => x.TranslatedText).HasMaxLength(AiLimits.TranslationOutputMaxLength).IsRequired();
        entity.Property(x => x.ExplanationJson).IsRequired();
        entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

        entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.UserId, x.RequestId });
    }
}
