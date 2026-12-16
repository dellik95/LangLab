using LangLab.Content.Domain.Entities;
using LangLab.Content.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ExerciseSessionItemConfiguration : IEntityTypeConfiguration<ExerciseSessionItem>
{
    private const int ExerciseTypeMaxLength = 32;
    private const int AccentPolicyMaxLength = 16;
    private const int GradeStatusMaxLength = 32;
    private const string TableName = "ExerciseSessionItems";
    private const string DefaultGradeStatus = "Graded";

    public void Configure(EntityTypeBuilder<ExerciseSessionItem> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.ExerciseType).HasConversion<string>().HasMaxLength(ExerciseTypeMaxLength).IsRequired();
        entity.Property(x => x.AccentPolicy).HasConversion<string>().HasMaxLength(AccentPolicyMaxLength).IsRequired();
        entity.Property(x => x.GradeStatus).HasMaxLength(GradeStatusMaxLength).HasDefaultValue(DefaultGradeStatus).IsRequired();
        entity.Property(x => x.PromptSnapshotJson).IsRequired();
        entity.Property(x => x.AnswerKeySnapshotJson).IsRequired();
        entity.HasIndex(x => new { x.SessionId, x.Position }).IsUnique();
    }
}
