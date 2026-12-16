using LangLab.Content.Domain.Constants;
using LangLab.Content.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Content.Infrastructure.Persistence.Configurations;

internal sealed class ExerciseAttemptConfiguration : IEntityTypeConfiguration<ExerciseAttempt>
{
    private const string TableName = "ExerciseAttempts";

    public void Configure(EntityTypeBuilder<ExerciseAttempt> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.RequestId).HasMaxLength(ExerciseLimits.RequestIdMaxLength).IsRequired();
        entity.Property(x => x.SubmittedAnswerJson).IsRequired();
        entity.Property(x => x.FeedbackJson).IsRequired();
        entity.HasIndex(x => new { x.SessionId, x.RequestId }).IsUnique();
        entity.HasIndex(x => x.SessionItemId);
    }
}
