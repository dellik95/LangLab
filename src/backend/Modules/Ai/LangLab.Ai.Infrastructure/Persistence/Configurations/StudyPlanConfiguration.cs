using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class StudyPlanConfiguration : IEntityTypeConfiguration<StudyPlan>
{
    private const int StateMaxLength = 24;
    private const string TableName = "StudyPlans";

    public void Configure(EntityTypeBuilder<StudyPlan> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.InstructionLocale).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.LevelCode).HasMaxLength(AiLimits.LevelCodeMaxLength).IsRequired();
        entity.Property(x => x.State).HasConversion<string>().HasMaxLength(StateMaxLength).IsRequired();
        entity.Property(x => x.Rationale).IsRequired();
        entity.Property(x => x.SourceSnapshotJson).IsRequired();
        entity.Property(x => x.PromptVersion).HasMaxLength(AiLimits.VersionMaxLength).IsRequired();
        entity.Property(x => x.Model).HasMaxLength(AiLimits.ModelMaxLength).IsRequired();
        entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

        entity.HasMany(x => x.Items)
            .WithOne()
            .HasForeignKey(i => i.StudyPlanId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasIndex(x => new { x.OwnerUserId, x.TargetLanguage, x.Version }).IsUnique();
        entity.HasIndex(x => new { x.OwnerUserId, x.TargetLanguage, x.State });
    }
}
