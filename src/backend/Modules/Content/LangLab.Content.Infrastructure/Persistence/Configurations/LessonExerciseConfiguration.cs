using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class LessonExerciseConfiguration : IEntityTypeConfiguration<LessonExercise>
{
    private const string TableName = "LessonExercises";

    public void Configure(EntityTypeBuilder<LessonExercise> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.LessonId, x.ExerciseId }).IsUnique();
        entity.HasIndex(x => new { x.LessonId, x.Position });

        entity.HasOne<Lesson>()
            .WithMany()
            .HasForeignKey(x => x.LessonId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
