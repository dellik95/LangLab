using LangLab.Identity.Contracts;
using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    private const string TableName = "Roles";

    public void Configure(EntityTypeBuilder<Role> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Code).HasMaxLength(IdentityLimits.RoleCodeMaxLength).IsRequired();
        entity.Property(x => x.Name).HasMaxLength(IdentityLimits.RoleNameMaxLength).IsRequired();
        entity.HasIndex(x => x.Code).IsUnique();

        entity.HasData(
            Role.Create(IdentityRoleIds.Student, IdentityRoles.Student, IdentityRoleNames.StudentDisplayName),
            Role.Create(IdentityRoleIds.Administrator, IdentityRoles.Administrator, IdentityRoleNames.AdministratorDisplayName),
            Role.Create(IdentityRoleIds.Editor, IdentityRoles.Editor, IdentityRoleNames.EditorDisplayName),
            Role.Create(IdentityRoleIds.Reviewer, IdentityRoles.Reviewer, IdentityRoleNames.ReviewerDisplayName),
            Role.Create(IdentityRoleIds.Publisher, IdentityRoles.Publisher, IdentityRoleNames.PublisherDisplayName),
            Role.Create(IdentityRoleIds.Support, IdentityRoles.Support, IdentityRoleNames.SupportDisplayName));
    }
}
