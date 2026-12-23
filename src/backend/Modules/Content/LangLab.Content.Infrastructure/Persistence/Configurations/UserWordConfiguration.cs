using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class UserWordConfiguration : IEntityTypeConfiguration<UserWord>
{
    private const int SourceTypeMaxLength = 32;
    private const string TableName = "UserWords";
    private const string IndexFilter = "[LexemeId] IS NOT NULL";

    public void Configure(EntityTypeBuilder<UserWord> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.Lemma).HasMaxLength(VocabularyLimits.LemmaMaxLength).IsRequired();
        entity.Property(x => x.NormalizedLemma).HasMaxLength(VocabularyLimits.LemmaMaxLength).UseCollation("Latin1_General_100_BIN2");
        entity.Property(x => x.InstructionLocale).HasMaxLength(ContentLimits.LanguageCodeMaxLength);
        entity.Property(x => x.Translation).HasMaxLength(VocabularyLimits.TranslationMaxLength).IsRequired();
        entity.Property(x => x.Example).HasMaxLength(VocabularyLimits.ExampleMaxLength).IsRequired();
        entity.Property(x => x.Topic).HasMaxLength(VocabularyLimits.TopicMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.PartOfSpeech).HasMaxLength(VocabularyLimits.PartOfSpeechMaxLength).IsRequired();
        entity.Property(x => x.PronunciationIpa).HasMaxLength(VocabularyLimits.PronunciationMaxLength);
        entity.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(SourceTypeMaxLength).IsRequired();
        entity.Property(x => x.SourceId).HasMaxLength(VocabularyLimits.SourceIdMaxLength);

        entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.UserId, x.TargetLanguage, x.InstructionLocale, x.NormalizedLemma });
        entity.HasIndex(x => new { x.UserId, x.LexemeId, x.InstructionLocale })
            .IsUnique()
            .HasFilter(IndexFilter);

        entity.HasOne<Lexeme>()
            .WithMany()
            .HasForeignKey(x => x.LexemeId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        entity.HasOne(x => x.ReviewState)
            .WithOne()
            .HasForeignKey<UserWordReviewState>(rs => rs.UserWordId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
