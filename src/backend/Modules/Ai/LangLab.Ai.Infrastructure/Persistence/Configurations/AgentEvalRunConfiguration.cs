using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class AgentEvalRunConfiguration : IEntityTypeConfiguration<AgentEvalRun>
{
    private const string TableName = "AgentEvalRuns";

    public void Configure(EntityTypeBuilder<AgentEvalRun> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
        entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.DetailsJson).IsRequired();

        entity.HasOne<AgentVersion>()
            .WithMany()
            .HasForeignKey(x => x.AgentVersionId)
            .OnDelete(DeleteBehavior.Cascade);

        entity.HasIndex(x => new { x.AgentVersionId, x.ExecutedAtUtc });
        entity.HasIndex(x => new { x.AgentKey, x.ExecutedAtUtc });
    }
}
