using LangLab.Ai.Domain.Constants;
using LangLab.Ai.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Ai.Infrastructure.Persistence.Configurations;

internal sealed class AiSafetyReportConfiguration : IEntityTypeConfiguration<AiSafetyReport>
{
    private const int StatusMaxLength = 24;
    private const int ResolutionNoteMaxLength = 1000;
    private const string TableName = "AiSafetyReports";

    public void Configure(EntityTypeBuilder<AiSafetyReport> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.AgentKey).HasMaxLength(AiLimits.AgentKeyMaxLength).IsRequired();
        entity.Property(x => x.TraceId).HasMaxLength(AiLimits.TraceIdMaxLength).IsRequired();
        entity.Property(x => x.Reason).HasMaxLength(AiLimits.ReportReasonMaxLength).IsRequired();
        entity.Property(x => x.Snippet).HasMaxLength(AiLimits.ReportSnippetMaxLength);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.ResolutionNote).HasMaxLength(ResolutionNoteMaxLength);

        entity.HasIndex(x => x.TraceId);
        entity.HasIndex(x => x.CreatedAtUtc);
    }
}
