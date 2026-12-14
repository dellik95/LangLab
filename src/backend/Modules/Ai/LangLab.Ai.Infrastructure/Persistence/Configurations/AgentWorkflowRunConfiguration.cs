using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class AgentWorkflowRunConfiguration : IEntityTypeConfiguration<AgentWorkflowRun>
{
    private const int WorkflowKindMaxLength = 64;
    private const int StatusMaxLength = 24;
    private const string TableName = "AgentWorkflowRuns";

    public void Configure(EntityTypeBuilder<AgentWorkflowRun> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.RequestId).HasMaxLength(AiLimits.RequestIdMaxLength).IsRequired();
        entity.Property(x => x.WorkflowKind).HasMaxLength(WorkflowKindMaxLength).IsRequired();
        entity.Property(x => x.TargetLanguage).HasMaxLength(AiLimits.LanguageCodeMaxLength).IsRequired();
        entity.Property(x => x.Status).HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.StepsJson).IsRequired();
        entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();

        entity.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
        entity.HasIndex(x => x.TraceId);
    }
}
