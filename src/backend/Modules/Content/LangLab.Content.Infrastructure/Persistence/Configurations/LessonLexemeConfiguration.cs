using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class LessonLexemeConfiguration : IEntityTypeConfiguration<LessonLexeme>
{
    private const string TableName = "LessonLexemes";

    public void Configure(EntityTypeBuilder<LessonLexeme> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.ContextExample).HasMaxLength(VocabularyLimits.ExampleMaxLength).IsRequired();
        entity.HasIndex(x => new { x.LessonId, x.LexemeId }).IsUnique();
        entity.HasIndex(x => new { x.LessonId, x.Position });

        entity.HasOne<Lesson>()
            .WithMany()
            .HasForeignKey(x => x.LessonId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
