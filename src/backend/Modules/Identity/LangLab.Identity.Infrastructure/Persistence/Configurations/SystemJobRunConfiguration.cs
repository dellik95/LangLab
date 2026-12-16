using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class SystemJobRunConfiguration : IEntityTypeConfiguration<SystemJobRun>
{
    private const int JobTypeMaxLength = 96;
    private const int BusinessKeyMaxLength = 160;
    private const int QueueMaxLength = 48;
    private const int StatusMaxLength = 24;
    private const int ErrorMessageMaxLength = 1000;
    private const int TraceIdMaxLength = 128;
    private const string TableName = "SystemJobRuns";

    public void Configure(EntityTypeBuilder<SystemJobRun> entity)
    {
        entity.ToTable(TableName);
        entity.Property(x => x.Status).IsConcurrencyToken();
        entity.Property(x => x.Attempt).IsConcurrencyToken();
        entity.HasKey(x => x.Id);
        entity.Property(x => x.JobType).HasMaxLength(JobTypeMaxLength).IsRequired();
        entity.Property(x => x.BusinessKey).HasMaxLength(BusinessKeyMaxLength).IsRequired();
        entity.Property(x => x.Queue).HasMaxLength(QueueMaxLength).IsRequired();
        entity.Property(x => x.Status).HasMaxLength(StatusMaxLength).IsRequired();
        entity.Property(x => x.ErrorMessage).HasMaxLength(ErrorMessageMaxLength);
        entity.Property(x => x.TraceId).HasMaxLength(TraceIdMaxLength).IsRequired();
        entity.HasIndex(x => x.BusinessKey);
        entity.HasIndex(x => x.StartedAtUtc);
    }
}
