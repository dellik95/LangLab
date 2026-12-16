using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class WritingReviewConfiguration : IEntityTypeConfiguration<WritingReview>
{
    private const string TableName = "WritingReviews";

    public void Configure(EntityTypeBuilder<WritingReview> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.WritingType).HasMaxLength(AiLimits.WritingTypeMaxLength).IsRequired();
        entity.Property(x => x.SourceText).IsRequired();
        entity.Property(x => x.CorrectedText).IsRequired();
        entity.Property(x => x.SummaryFeedback).IsRequired();
        entity.Property(x => x.AnnotationsJson).IsRequired();
        entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
        entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength).IsRequired();
        entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

        entity.HasIndex(x => new { x.OwnerUserId, x.CreatedAtUtc });
    }
}
