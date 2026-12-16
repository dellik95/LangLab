using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class GeneratedExerciseConfiguration : IEntityTypeConfiguration<GeneratedExercise>
{
    private const int ExerciseTypeMaxLength = 32;
    private const int DifficultyMaxLength = 24;
    private const int AccentPolicyMaxLength = 24;
    private const int DirectionMaxLength = 32;
    private const int AiAuthorAttributionMaxLength = 128;
    private const int ReviewStatusMaxLength = 32;
    private const string TableName = "GeneratedExercises";

    public void Configure(EntityTypeBuilder<GeneratedExercise> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.ExerciseType).HasMaxLength(ExerciseTypeMaxLength).IsRequired();
        entity.Property(x => x.Difficulty).HasMaxLength(DifficultyMaxLength).IsRequired();
        entity.Property(x => x.AccentPolicy).HasMaxLength(AccentPolicyMaxLength).IsRequired();
        entity.Property(x => x.Direction).HasMaxLength(DirectionMaxLength);
        entity.Property(x => x.Topic).HasMaxLength(AiLimits.ExerciseTopicMaxLength).IsRequired();
        entity.Property(x => x.Prompt).IsRequired();
        entity.Property(x => x.Explanation).IsRequired();
        entity.Property(x => x.PayloadJson).IsRequired();
        entity.Property(x => x.AnswerKeyJson).IsRequired();
        entity.Property(x => x.AiAuthorAttribution).HasMaxLength(AiAuthorAttributionMaxLength).IsRequired();
        entity.Property(x => x.ReviewStatus).HasConversion<string>().HasMaxLength(ReviewStatusMaxLength).IsRequired();

        entity.HasIndex(x => new { x.JobId, x.Position }).IsUnique();
    }
}
