using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class LexemeTranslationConfiguration : IEntityTypeConfiguration<LexemeTranslation>
{
    private const string TableName = "LexemeTranslations";

    public void Configure(EntityTypeBuilder<LexemeTranslation> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.InstructionLocale).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.Translation).HasMaxLength(VocabularyLimits.TranslationMaxLength).IsRequired();
        entity.Property(x => x.Notes).HasMaxLength(VocabularyLimits.NotesMaxLength);
        entity.HasIndex(x => new { x.LexemeId, x.InstructionLocale }).IsUnique();
    }
}
