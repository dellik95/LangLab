using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ExerciseOptionConfiguration : IEntityTypeConfiguration<ExerciseOption>
{
    private const string TableName = "ExerciseOptions";

    public void Configure(EntityTypeBuilder<ExerciseOption> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Text).HasMaxLength(ExerciseLimits.OptionTextMaxLength).IsRequired();
        entity.HasIndex(x => new { x.ExerciseId, x.Position });
    }
}
