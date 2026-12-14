using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.BuildingBlocks.Infrastructure.Persistence;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class LessonConfiguration : IEntityTypeConfiguration<Lesson>
{
    private const int StatusMaxLength = 32;
    private const int ReviewStatusMaxLength = 24;
    private const int ReviewCommentMaxLength = 1000;
    private const string TableName = "Lessons";
    private const string IndexFilter = "[SourceKey] IS NOT NULL";

    public void Configure(EntityTypeBuilder<Lesson> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Slug).HasMaxLength(ValidationLimits.SlugMaxLength).IsRequired();
        entity.Property(x => x.Title).HasMaxLength(ValidationLimits.TitleMaxLength).IsRequired();
        entity.Property(x => x.Summary).HasMaxLength(ValidationLimits.SummaryMaxLength).IsRequired();
        entity.Property(x => x.TheoryText).IsRequired();
        entity.Property(x => x.ExamplesText).IsRequired();
        entity.Property(x => x.ContentJson);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.ReviewStatus)
            .HasConversion<string>()
            .HasMaxLength(ReviewStatusMaxLength)
            .HasDefaultValue(LessonReviewStatus.Draft)
            .HasSentinel((LessonReviewStatus)DatabaseConfiguration.UnsetEnumValue)
            .IsRequired();
        entity.Property(x => x.ReviewComment).HasMaxLength(ReviewCommentMaxLength);
        entity.Property(x => x.SourceKey).HasMaxLength(ContentLimits.SourceKeyMaxLength);
        entity.Property(x => x.RowVersion).IsRowVersion();

        entity.HasIndex(x => new { x.ModuleId, x.Slug }).IsUnique();
        entity.HasIndex(x => new { x.ModuleId, x.Position });
        entity.HasIndex(x => x.SourceKey).IsUnique().HasFilter(IndexFilter);
    }
}
