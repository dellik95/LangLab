using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class SpeechAttemptConfiguration : IEntityTypeConfiguration<SpeechAttempt>
{
    private const int PromptIdMaxLength = 64;
    private const int ExpectedTextMaxLength = 500;
    private const int AudioContentTypeMaxLength = 64;
    private const int TranscriptMaxLength = 1000;
    private const int StatusMaxLength = 24;
    private const string TableName = "SpeechAttempts";

    public void Configure(EntityTypeBuilder<SpeechAttempt> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.PromptId).HasMaxLength(PromptIdMaxLength).IsRequired();
        entity.Property(x => x.ExpectedText).HasMaxLength(ExpectedTextMaxLength).IsRequired();
        entity.Property(x => x.AudioContentType).HasMaxLength(AudioContentTypeMaxLength);
        entity.Property(x => x.Transcript).HasMaxLength(TranscriptMaxLength).IsRequired();
        entity.Property(x => x.SummaryFeedback).IsRequired();
        entity.Property(x => x.FeedbackJson).IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
        entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength).IsRequired();
        entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

        entity.HasIndex(x => new { x.OwnerUserId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.ExpiresAtUtc, x.AudioDeletedAtUtc });
    }
}
