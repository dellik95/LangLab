using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class GrammarExampleConfiguration : IEntityTypeConfiguration<GrammarExample>
{
    private const int TargetTextMaxLength = 500;
    private const int TranslationUkMaxLength = 500;
    private const int TranslationEnMaxLength = 500;
    private const int NoteUkMaxLength = 300;
    private const int NoteEnMaxLength = 300;
    private const string TableName = "GrammarExamples";

    public void Configure(EntityTypeBuilder<GrammarExample> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetText).HasMaxLength(TargetTextMaxLength).IsRequired();
        entity.Property(x => x.TranslationUk).HasMaxLength(TranslationUkMaxLength).IsRequired();
        entity.Property(x => x.TranslationEn).HasMaxLength(TranslationEnMaxLength).IsRequired();
        entity.Property(x => x.NoteUk).HasMaxLength(NoteUkMaxLength);
        entity.Property(x => x.NoteEn).HasMaxLength(NoteEnMaxLength);
        entity.HasIndex(x => new { x.GrammarTopicId, x.Position });
    }
}
