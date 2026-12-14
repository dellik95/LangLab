using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    private const int ActionMaxLength = 64;
    private const string TableName = "AuditEntries";

    public void Configure(EntityTypeBuilder<AuditEntry> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Action).HasConversion<string>().HasMaxLength(ActionMaxLength).IsRequired();
        entity.Property(x => x.TraceId).HasMaxLength(IdentityLimits.TraceIdMaxLength).IsRequired();
        entity.HasIndex(x => x.CreatedAtUtc);
        entity.HasIndex(x => x.TargetId);
    }
}
