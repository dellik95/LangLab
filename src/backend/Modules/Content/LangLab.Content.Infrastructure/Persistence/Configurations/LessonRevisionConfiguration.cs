using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class LessonRevisionConfiguration : IEntityTypeConfiguration<LessonRevision>
{
    private const int ChangeSummaryMaxLength = 500;
    private const string TableName = "LessonRevisions";

    public void Configure(EntityTypeBuilder<LessonRevision> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.Title).HasMaxLength(ValidationLimits.TitleMaxLength).IsRequired();
        entity.Property(x => x.Summary).HasMaxLength(ValidationLimits.SummaryMaxLength).IsRequired();
        entity.Property(x => x.TheoryText).IsRequired();
        entity.Property(x => x.ExamplesText).IsRequired();
        entity.Property(x => x.ChangeSummary).HasMaxLength(ChangeSummaryMaxLength);

        entity.HasOne<Lesson>()
            .WithMany()
            .HasForeignKey(x => x.LessonId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasIndex(x => new { x.LessonId, x.RevisionNumber }).IsUnique();
    }
}
