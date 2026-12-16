using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class RefreshSessionConfiguration : IEntityTypeConfiguration<RefreshSession>
{
    private const int DeviceSummaryMaxLength = 160;
    private const int MaskedIpMaxLength = 64;
    private const string TableName = "RefreshSessions";
    private const string DefaultDeviceSummary = "Web browser";

    public void Configure(EntityTypeBuilder<RefreshSession> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.TokenHash).HasMaxLength(IdentityLimits.TokenHashMaxLength).IsRequired();
        entity.Property(x => x.DeviceInfo).HasMaxLength(IdentityLimits.DeviceInfoMaxLength).IsRequired();
        entity.Property(x => x.DeviceSummary).HasMaxLength(DeviceSummaryMaxLength).HasDefaultValue(DefaultDeviceSummary).IsRequired();
        entity.Property(x => x.MaskedIp).HasMaxLength(MaskedIpMaxLength);
        entity.Property(x => x.RowVersion).IsRowVersion();
        entity.HasIndex(x => x.TokenHash).IsUnique();
        entity.HasIndex(x => new { x.UserId, x.RevokedAtUtc });
        entity.HasIndex(x => x.FamilyId);
    }
}
