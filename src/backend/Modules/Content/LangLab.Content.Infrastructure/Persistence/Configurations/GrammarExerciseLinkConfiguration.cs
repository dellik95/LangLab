using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class GrammarExerciseLinkConfiguration : IEntityTypeConfiguration<GrammarExerciseLink>
{
    private const string TableName = "GrammarExerciseLinks";

    public void Configure(EntityTypeBuilder<GrammarExerciseLink> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.GrammarTopicId, x.ExerciseId }).IsUnique();
        entity.HasOne<Exercise>()
            .WithMany()
            .HasForeignKey(x => x.ExerciseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
