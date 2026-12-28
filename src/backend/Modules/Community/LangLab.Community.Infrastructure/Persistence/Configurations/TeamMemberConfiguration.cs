using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Community.Domain.Teams;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Community.Infrastructure.Persistence.Configurations;

internal sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>
{
    private const int DisplayNameMaxLength = 120;
    private const int EmailMaxLength = 256;
    private const int RoleMaxLength = 24;
    private const string TableName = "TeamMembers";
    private const string IndexFilter = "[RemovedAtUtc] IS NULL";

    public void Configure(EntityTypeBuilder<TeamMember> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.DisplayName).HasMaxLength(DisplayNameMaxLength).IsRequired();
        entity.Property(x => x.Email).HasMaxLength(EmailMaxLength).IsRequired();
        entity.Property(x => x.Role).HasMaxLength(RoleMaxLength).IsRequired();
        entity.HasIndex(x => new { x.TeamId, x.UserId }).IsUnique().HasFilter(IndexFilter);
        entity.HasIndex(x => x.UserId);
    }
}
