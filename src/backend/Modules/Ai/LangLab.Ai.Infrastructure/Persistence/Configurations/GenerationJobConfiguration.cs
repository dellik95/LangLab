using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class GenerationJobConfiguration : IEntityTypeConfiguration<GenerationJob>
{
    private const int ExerciseTypeMaxLength = 32;
    private const int StatusMaxLength = 24;
    private const string TableName = "GenerationJobs";

    public void Configure(EntityTypeBuilder<GenerationJob> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.RequestId).HasMaxLength(AiLimits.RequestIdMaxLength).IsRequired();
        entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.Topic).HasMaxLength(AiLimits.ExerciseTopicMaxLength).IsRequired();
        entity.Property(x => x.ExerciseType).HasMaxLength(ExerciseTypeMaxLength).IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired().IsConcurrencyToken();
        entity.HasIndex(x => new { x.Status, x.CreatedAtUtc, x.Id });
        entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength);
        entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength);
        entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength);
        entity.Property(x => x.ErrorCode).HasMaxLength(AiLimits.ErrorCodeMaxLength);
        entity.Property(x => x.StartRequestKey).HasMaxLength(AiLimits.RequestIdMaxLength);

        entity.HasMany(x => x.Exercises)
            .WithOne()
            .HasForeignKey(e => e.JobId)
            .OnDelete(DeleteBehavior.Cascade);
        entity.Navigation(x => x.Exercises).UsePropertyAccessMode(PropertyAccessMode.Field);

        entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
        entity.HasIndex(x => new { x.UserId, x.RequestId }).IsUnique();
    }
}
