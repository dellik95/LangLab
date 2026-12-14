using LangLab.BuildingBlocks.Domain.Constants;
using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ExerciseConfiguration : IEntityTypeConfiguration<Exercise>
{
    private const int TypeMaxLength = 32;
    private const int DifficultyMaxLength = 16;
    private const int AccentPolicyMaxLength = 16;
    private const int DirectionMaxLength = 32;
    private const int StatusMaxLength = 32;
    private const string TableName = "Exercises";
    private const string IndexFilter = "[SourceKey] IS NOT NULL";

    public void Configure(EntityTypeBuilder<Exercise> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage)
            .HasConversion(v => v.Value, v => LanguageCode.FromTrusted(v))
            .HasMaxLength(ContentLimits.LanguageCodeMaxLength)
            .IsRequired();
        entity.Property(x => x.InstructionLocale).HasMaxLength(ContentLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.LevelScale).HasMaxLength(ContentLimits.LevelScaleMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(ValidationLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(TypeMaxLength).IsRequired();
        entity.Property(x => x.Difficulty).HasConversion<string>().HasMaxLength(DifficultyMaxLength).IsRequired();
        entity.Property(x => x.AccentPolicy).HasConversion<string>().HasMaxLength(AccentPolicyMaxLength).IsRequired();
        entity.Property(x => x.Direction).HasConversion<string>().HasMaxLength(DirectionMaxLength);
        entity.Property(x => x.Topic).HasMaxLength(ExerciseLimits.TopicMaxLength).IsRequired();
        entity.Property(x => x.Prompt).HasMaxLength(ExerciseLimits.PromptMaxLength).IsRequired();
        entity.Property(x => x.Hint).HasMaxLength(ExerciseLimits.HintMaxLength);
        entity.Property(x => x.Explanation).HasMaxLength(ExerciseLimits.ExplanationMaxLength).IsRequired();
        entity.Property(x => x.PayloadJson).IsRequired();
        entity.Property(x => x.AnswerKeyJson).IsRequired();
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.SourceKey).HasMaxLength(ContentLimits.SourceKeyMaxLength);
        entity.Property(x => x.RowVersion).IsRowVersion();

        entity.HasIndex(x => new { x.TargetLanguage, x.Status, x.Type, x.LevelCode });
        entity.HasIndex(x => x.SourceKey)
            .IsUnique()
            .HasFilter(IndexFilter);

        entity.HasMany(x => x.Options)
            .WithOne()
            .HasForeignKey(o => o.ExerciseId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasMany(x => x.LessonLinks)
            .WithOne()
            .HasForeignKey(le => le.ExerciseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
