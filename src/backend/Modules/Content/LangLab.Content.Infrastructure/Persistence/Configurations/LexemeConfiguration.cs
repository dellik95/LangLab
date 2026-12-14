using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class LexemeConfiguration : IEntityTypeConfiguration<Lexeme>
{
    private const string TableName = "Lexemes";

    public void Configure(EntityTypeBuilder<Lexeme> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.Lemma).HasMaxLength(VocabularyLimits.LemmaMaxLength).IsRequired();
        entity.Property(x => x.NormalizedLemma).HasMaxLength(VocabularyLimits.LemmaMaxLength).IsRequired();
        entity.Property(x => x.PartOfSpeech).HasMaxLength(VocabularyLimits.PartOfSpeechMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.GrammarAttributesJson).IsRequired();
        entity.Property(x => x.PronunciationIpa).HasMaxLength(VocabularyLimits.PronunciationMaxLength);
        entity.Property(x => x.RowVersion).IsRowVersion();

        entity.HasIndex(x => new { x.TargetLanguage, x.NormalizedLemma, x.PartOfSpeech }).IsUnique();

        entity.HasMany(x => x.Translations)
            .WithOne()
            .HasForeignKey(t => t.LexemeId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasMany(x => x.LessonLinks)
            .WithOne()
            .HasForeignKey(ll => ll.LexemeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
