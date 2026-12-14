using LangLab.Identity.Domain.Constants;
using LangLab.Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LangLab.Identity.Infrastructure.Persistence.Configurations;

internal sealed class UserConsentConfiguration : IEntityTypeConfiguration<UserConsent>
{
    private const int DocumentTypeMaxLength = 32;
    private const string TableName = "UserConsents";

    public void Configure(EntityTypeBuilder<UserConsent> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(x => x.Id);
        entity.Property(x => x.DocumentType).HasConversion<string>().HasMaxLength(DocumentTypeMaxLength).IsRequired();
        entity.Property(x => x.DocumentVersion).HasMaxLength(IdentityLimits.DocumentVersionMaxLength).IsRequired();
        entity.Property(x => x.IpHash).HasMaxLength(IdentityLimits.IpHashMaxLength).IsRequired();
        entity.HasIndex(x => new { x.UserId, x.DocumentType, x.AcceptedAtUtc });
    }
}
