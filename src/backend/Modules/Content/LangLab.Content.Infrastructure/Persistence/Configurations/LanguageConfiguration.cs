using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class LanguageConfiguration : IEntityTypeConfiguration<Language>
{
    private const int WritingDirectionMaxLength = 16;
    private const string TableName = "Languages";

    public void Configure(EntityTypeBuilder<Language> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Code);
        entity.Property(x => x.Code)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.DefaultVariant).HasMaxLength(ContentLimits.DefaultVariantMaxLength).IsRequired();
        entity.Property(x => x.NativeName).HasMaxLength(ContentLimits.NativeNameMaxLength).IsRequired();
        entity.Property(x => x.DisplayNamesJson).IsRequired();
        entity.Property(x => x.LevelScale).HasMaxLength(ContentLimits.LevelScaleMaxLength).IsRequired();
        entity.Property(x => x.WritingDirection).HasConversion<string>().HasMaxLength(WritingDirectionMaxLength).IsRequired();
        entity.Property(x => x.AccentColor).HasMaxLength(ContentLimits.AccentColorMaxLength).IsRequired();
        entity.Property(x => x.SpecialCharsJson).IsRequired();
        entity.Property(x => x.TtsVoice).HasMaxLength(ContentLimits.VoiceNameMaxLength).IsRequired();
        entity.Property(x => x.SttLocale).HasMaxLength(ContentLimits.SttLocaleMaxLength).IsRequired();
        entity.Property(x => x.NormalizationProfile).HasMaxLength(ContentLimits.NormalizationProfileMaxLength).IsRequired();

        entity.HasData(Language.Create(
            LanguageCode.FromTrusted(SpanishLanguageSeed.Code),
            SpanishLanguageSeed.DefaultVariant,
            SpanishLanguageSeed.NativeName,
            SpanishLanguageSeed.DisplayNamesJson,
            isEnabled: true,
            SpanishLanguageSeed.LevelScale,
            WritingDirection.Ltr,
            SpanishLanguageSeed.AccentColor,
            SpanishLanguageSeed.SpecialCharsJson,
            SpanishLanguageSeed.TtsVoice,
            SpanishLanguageSeed.SttLocale,
            SpanishLanguageSeed.NormalizationProfile));
    }
}
