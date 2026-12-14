using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class RoleAssignmentConfiguration : IEntityTypeConfiguration<RoleAssignment>
{
    private const int ScopeTypeMaxLength = 32;
    private const string TableName = "RoleAssignments";

    public void Configure(EntityTypeBuilder<RoleAssignment> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.ScopeType).HasConversion<string>().HasMaxLength(ScopeTypeMaxLength).IsRequired();
        entity.Property(x => x.ScopeId).HasMaxLength(IdentityLimits.ScopeIdMaxLength);
        entity.Property(x => x.RowVersion).IsRowVersion();

        entity.HasOne(x => x.Role)
            .WithMany()
            .HasForeignKey(x => x.RoleId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new { x.UserId, x.RoleId, x.ScopeType, x.ScopeId }).IsUnique();
    }
}
