using LangLab.BuildingBlocks.Domain.ValueObjects;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class ExternalLoginConfiguration : IEntityTypeConfiguration<ExternalLogin>
{
    private const int IssuerMaxLength = 32;
    private const int SubjectMaxLength = 200;
    private const int EmailMaxLength = 256;
    private const string TableName = "ExternalLogins";

    public void Configure(EntityTypeBuilder<ExternalLogin> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Issuer).HasMaxLength(IssuerMaxLength).IsRequired();
        entity.Property(x => x.Subject).HasMaxLength(SubjectMaxLength).IsRequired();
        entity.Property(x => x.Email).HasMaxLength(EmailMaxLength).IsRequired();
        entity.HasIndex(x => new { x.Issuer, x.Subject }).IsUnique();
        entity.HasIndex(x => x.UserId);
    }
}
